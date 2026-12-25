using Microsoft.ML;
using Microsoft.ML.Data;
using Microsoft.ML.Trainers;
using ML.DataPreparation;

namespace ML.Models
{
    /// <summary>
    /// trains and evaluates logistic regression and averaged perceptron models
    /// </summary>
    public class BinaryClassificationModel
    {
        private const int PerceptronIterations = 20;
        private const string LabelColumn = "Label";
        private const string FeatureColumn = "Features";
        private const string PredictedLabelColumn = "PredictedLabel";
        private const string ScoreColumn = "Score";
        private const string ProbabilityColumn = "Probability";

        private readonly MLContext _ml;
        private ITransformer? _model;
        private double _threshold = 0.5;
        private bool _hasProbability;

        public double Threshold => _threshold;
        public BinaryModelEvaluation? LastEvaluation { get; private set; }

        public BinaryClassificationModel(MLContext mlContext)
        {
            _ml = mlContext
                ?? throw new ArgumentNullException(nameof(mlContext));
        }

        /// <summary>
        /// trains logistic regression with standardized features and class weights
        /// </summary>
        public ITransformer TrainLogisticRegression(IDataView train)
        {
            ClearEvaluation();
            RequireBothClasses(train, "Training");

            // compute weights from the current training fold
            var weightedTrain = BinaryClassWeighting
                .CreateWeightEstimator(_ml, train)
                .Fit(train)
                .Transform(train);

            var options = new LbfgsLogisticRegressionBinaryTrainer.Options
            {
                LabelColumnName = LabelColumn,
                FeatureColumnName = FeatureColumn,
                ExampleWeightColumnName = "Weight",
                L1Regularization = 0.01f,
                L2Regularization = 0.05f,
                MaximumNumberOfIterations = 150
            };

            var pipeline = CreateImputationEstimator(train)
                .Append(_ml.Transforms.NormalizeMeanVariance(FeatureColumn))
                .Append(_ml.BinaryClassification.Trainers.LbfgsLogisticRegression(options));

            _model = pipeline.Fit(weightedTrain);

            _hasProbability = true;
            _threshold = SharedClassThresholdOptimizer.ReferenceThreshold(_hasProbability);

            return _model;
        }

        /// <summary>
        /// trains the averaged perceptron with standardized features and a raw score threshold
        /// </summary>
        public ITransformer TrainAveragedPerceptron(IDataView train)
        {
            ClearEvaluation();
            RequireBothClasses(train, "Training");

            var options = new AveragedPerceptronTrainer.Options
            {
                LabelColumnName = LabelColumn,
                FeatureColumnName = FeatureColumn,
                NumberOfIterations = PerceptronIterations
            };

            var pipeline = CreateImputationEstimator(train)
                .Append(_ml.Transforms.NormalizeMeanVariance(FeatureColumn))
                .Append(_ml.BinaryClassification.Trainers.AveragedPerceptron(options));

            _model = pipeline.Fit(train);

            _hasProbability = false;
            _threshold = SharedClassThresholdOptimizer.ReferenceThreshold(_hasProbability);

            return _model;
        }

        /// <summary>
        /// returns the default ML.NET metrics and stores the selected threshold results in LastEvaluation
        /// </summary>
        public BinaryClassificationMetrics EvaluateModel(IDataView testData) =>
            EvaluateAtThreshold(testData).NativeMetrics;

        /// <summary>
        /// scores the test rows once and applies the selected threshold
        /// </summary>
        public BinaryModelEvaluation EvaluateAtThreshold(IDataView testData)
        {
            ClearEvaluation();
            RequireBothClasses(testData, "Evaluation");

            var predictions = _ml.Data.Cache(Transform(testData));

            // use the noncalibrated evaluator when the classifier returns only raw scores
            BinaryClassificationMetrics metrics = _hasProbability
                ? _ml.BinaryClassification.Evaluate(
                    predictions,
                    labelColumnName: LabelColumn,
                    scoreColumnName: ScoreColumn,
                    probabilityColumnName: ProbabilityColumn,
                    predictedLabelColumnName: PredictedLabelColumn)
                : _ml.BinaryClassification.EvaluateNonCalibrated(
                    predictions,
                    labelColumnName: LabelColumn,
                    scoreColumnName: ScoreColumn,
                    predictedLabelColumnName: PredictedLabelColumn);

            // keep raw scores for ranking even when the decision uses probabilities
            var (scores, decisions, labels) = ReadPredictions(predictions);
            LastEvaluation = new BinaryModelEvaluation(metrics, _threshold, scores, decisions, labels);
            return LastEvaluation;
        }

        // read related columns in a single pass so each decision stays paired with its label
        private (float[] Scores, float[] Decisions, bool[] Labels) ReadPredictions(IDataView predictions)
        {
            if (_hasProbability)
            {
                var rows = _ml.Data.CreateEnumerable<ProbabilityPrediction>(predictions, false).ToArray();
                return (rows.Select(r => r.Score).ToArray(), rows.Select(r => r.Probability).ToArray(),
                    rows.Select(r => r.Label).ToArray());
            }

            var raw = _ml.Data.CreateEnumerable<ScorePrediction>(predictions, false).ToArray();
            var scores = raw.Select(r => r.Score).ToArray();
            return (scores, scores, raw.Select(r => r.Label).ToArray());
        }

        /// <summary>
        /// applies the fitted preprocessing steps and classifier to new rows
        /// </summary>
        public IDataView Transform(IDataView data)
        {
            EnsureTrained();

            ArgumentNullException.ThrowIfNull(data);

            return _model!.Transform(data);
        }

        /// <summary>
        /// returns raw scores and matching labels for ROC and precision-recall curves
        /// </summary>
        public (List<float> Scores, List<bool> Labels) GetRawScoresAndLabels(IDataView testData)
        {
            var rows = _ml.Data
                .CreateEnumerable<ScorePrediction>(
                    Transform(testData),
                    false)
                .ToList();

            return (
                rows.Select(row => row.Score).ToList(),
                rows.Select(row => row.Label).ToList());
        }

        /// <summary>
        /// returns logistic regression probabilities or averaged perceptron scores
        /// </summary>
        public (float[] Scores, bool[] Labels) GetDecisionScores(IDataView data)
        {
            var (_, decisions, labels) = ReadPredictions(Transform(data));
            return (decisions, labels);
        }

        /// <summary>
        /// applies a threshold selected on separate validation rows
        /// </summary>
        public void SetThreshold(double threshold)
        {
            EnsureTrained();
            if (!double.IsFinite(threshold) || _hasProbability && (threshold < 0 || threshold > 1))
                throw new ArgumentOutOfRangeException(nameof(threshold));
            ClearEvaluation();
            _threshold = threshold;
        }

        /// <summary>
        /// selects and stores the threshold with the highest validation F1
        /// </summary>
        public double OptimizeThresholdByF1(IDataView validationData)
        {
            EnsureTrained();
            ClearEvaluation();

            ArgumentNullException.ThrowIfNull(validationData);
            var (scores, labels) = GetDecisionScores(validationData);
            _threshold = SharedClassThresholdOptimizer.Select(scores, labels, _hasProbability).Threshold;

            return _threshold;
        }

        private void EnsureTrained()
        {
            if (_model == null)
            {
                throw new InvalidOperationException(
                    "Train the model before predicting or tuning");
            }
        }

        /// <summary>
        /// checks that both classes occur in the supplied data
        /// </summary>
        private void RequireBothClasses(IDataView data, string stage)
        {
            ArgumentNullException.ThrowIfNull(data);

            bool positive = false;
            bool negative = false;

            foreach (bool label in data.GetColumn<bool>(LabelColumn))
            {
                if (label)
                    positive = true;
                else
                    negative = true;

                if (positive && negative)
                    return;
            }

            throw new ArgumentException(
                stage + " data must contain both classes");
        }

        /// <summary>
        /// clears the test results after a change to the model or threshold
        /// </summary>
        private void ClearEvaluation() => LastEvaluation = null;

        private sealed class ProbabilityPrediction
        {
            public float Probability { get; set; }
            public float Score { get; set; }
            public bool Label { get; set; }
        }

        private sealed class ScorePrediction
        {
            public float Score { get; set; }
            public bool Label { get; set; }
        }

        /// <summary>
        /// fit replacement medians only on the current training rows
        /// validation and test rows use these same medians before scaling
        /// </summary>
        private IEstimator<ITransformer> CreateImputationEstimator(IDataView training)
        {
            if (training.Schema["Features"].Type is not VectorDataViewType { Size: > 0 } type)
                throw new ArgumentException("Features must be a vector of known size.");

            var schema = SchemaDefinition.Create(typeof(MeasurementRow));
            schema[nameof(MeasurementRow.Features)].ColumnType = type;
            var rows = _ml.Data.CreateEnumerable<MeasurementRow>(training, reuseRowObject: false)
                .Select(row => row.Features)
                .ToArray();

            var medians = new float[type.Size];
            var observed = new float[rows.Length];
            for (int i = 0; i < medians.Length; i++)
            {
                int count = 0;
                foreach (var values in rows)
                {
                    if (float.IsFinite(values[i]))
                        observed[count++] = values[i];
                }

                if (count == 0)
                    throw new ArgumentException($"Feature {i + 1} has no observed values in this training split.");

                Array.Sort(observed, 0, count);
                medians[i] = (float)(((double)observed[(count - 1) / 2] + observed[count / 2]) / 2);
            }

            // handle missing values in new rows even when the training column was complete
            return _ml.Transforms.CustomMapping<MeasurementRow, MeasurementRow>((input, output) =>
            {
                if (output.Features.Length != medians.Length)
                    output.Features = new float[medians.Length];

                for (int i = 0; i < medians.Length; i++)
                {
                    float value = input.Features[i];
                    output.Features[i] = float.IsNaN(value) ? medians[i] : value;
                }
            }, null, schema, schema);
        }

        private sealed class MeasurementRow
        {
            public float[] Features { get; set; } = [];
        }
    }
}
