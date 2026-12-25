using Microsoft.ML;
using Microsoft.ML.Data;
using Microsoft.ML.Transforms;
using Microsoft.ML.Transforms.Text;
using ML.DataPreparation;

namespace ML.Models
{
    /// <summary>
    /// trains the text classifiers and evaluates each message using its class scores
    /// </summary>
    public partial class TextualClassificationModel
    {
        private readonly MLContext _ml;
        private ITransformer? _model;
        private ITransformer? _featurePredictor;
        private bool _logScores;
        private double _temperature = 1.0;
        private double _threshold = 0.5;
        private string[] _classNames = [];

        /// <summary>
        /// stores the calibration temperature learned from training folds
        /// a value of one leaves the probabilities unchanged
        /// </summary>
        public double ProbabilityTemperature => _temperature;

        /// <summary>
        /// lists class names in the same order as the score vector and confusion matrix
        /// </summary>
        public IReadOnlyList<string> ClassNames => Array.AsReadOnly(_classNames);

        /// <summary>
        /// checks whether the model has exactly the ham and spam classes
        /// </summary>
        public bool IsSms =>
            _classNames.Length == 2 && _classNames.Contains("spam") && _classNames.Contains("ham");

        public TextualClassificationModel(MLContext ml)
        {
            _ml = ml ?? throw new ArgumentNullException(nameof(ml));
        }

        /// <summary>
        /// trains one FastForest per class using word and character features
        /// </summary>
        public ITransformer TrainFastForest(IDataView train) =>
            TrainFastForest(train, CancellationToken.None);

        /// <summary>
        /// checks for cancellation between feature extraction and fitting the forests
        /// </summary>
        public ITransformer TrainFastForest(IDataView train, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            // combine single words and word pairs with character trigrams
            var features = new TextFeaturizingEstimator.Options
            {
                KeepPunctuations = false,
                WordFeatureExtractor = new WordBagEstimator.Options
                {
                    NgramLength = 2,
                    UseAllLengths = true,
                    Weighting = NgramExtractingEstimator.WeightingCriteria.TfIdf
                },
                CharFeatureExtractor = new WordBagEstimator.Options
                {
                    NgramLength = 3,
                    UseAllLengths = false,
                    Weighting = NgramExtractingEstimator.WeightingCriteria.TfIdf
                }
            };

            var trainer = _ml.BinaryClassification.Trainers.FastForest(new()
            {
                Seed = 42,
                NumberOfLeaves = 40,
                NumberOfTrees = 120,
                MinimumExampleCountPerLeaf = 3,
                FeatureFraction = 0.8f
            });

            // sort label keys to keep the same class order across folds
            var vocabulary = _ml.Transforms.Conversion
                .MapValueToKey("Label", keyOrdinality: ValueToKeyMappingEstimator.KeyOrdinality.ByValue)
                .Append(_ml.Transforms.Text.FeaturizeText("Features", features, "Text"))
                .Fit(train);

            // check cancellation outside the ML.NET one-versus-all training callbacks
            cancellationToken.ThrowIfCancellationRequested();
            var prepared = _ml.Data.Cache(vocabulary.Transform(train));
            var pipeline = _ml.MulticlassClassification.Trainers.OneVersusAll(trainer, labelColumnName: "Label")
                .Append(_ml.Transforms.CopyColumns("PredictedLabelKey", "PredictedLabel"))
                .Append(_ml.Transforms.Conversion.MapKeyToValue("PredictedLabel"));

            var head = pipeline.Fit(prepared);
            var model = vocabulary.Append(head);
            cancellationToken.ThrowIfCancellationRequested();
            return FinishTraining(model, head, train, logScores: false);
        }

        /// <summary>
        /// trains Naive Bayes on balanced classes and calibrates the probabilities
        /// </summary>
        public ITransformer TrainNaiveBayes(IDataView train) =>
            TrainNaiveBayes(train, CancellationToken.None);

        /// <summary>
        /// estimates the calibration temperature on validation folds before fitting the final model
        /// </summary>
        public ITransformer TrainNaiveBayes(IDataView train, CancellationToken cancellationToken)
        {
            double temperature = TextualNaiveBayesCalibration.Fit(
                _ml, train, FitNaiveBayesPipeline, cancellationToken);

            cancellationToken.ThrowIfCancellationRequested();
            var model = FitNaiveBayesPipeline(_ml, train, out var predictor);
            cancellationToken.ThrowIfCancellationRequested();

            return FinishTraining(model, predictor, train, logScores: true, temperature);
        }

        /// <summary>
        /// learns a new vocabulary from each training fold to exclude validation messages
        /// </summary>
        private static ITransformer FitNaiveBayesPipeline(MLContext context, IDataView train) =>
            FitNaiveBayesPipeline(context, train, out _);

        private static ITransformer FitNaiveBayesPipeline(
            MLContext context, IDataView train, out ITransformer predictor)
        {
            var balanced = new TextualDataPreparation().BalanceData(context, train);
            var vocabulary = context.Transforms.Conversion
                .MapValueToKey("Label", keyOrdinality: ValueToKeyMappingEstimator.KeyOrdinality.ByValue)
                .Append(context.Transforms.Text.FeaturizeText("Features", new TextFeaturizingEstimator.Options(), "Text"))
                .Fit(balanced);
            var prepared = context.Data.Cache(vocabulary.Transform(balanced));
            var head = context.MulticlassClassification.Trainers.NaiveBayes("Label", "Features")
                .Append(context.Transforms.CopyColumns("PredictedLabelKey", "PredictedLabel"))
                .Append(context.Transforms.Conversion.MapKeyToValue("PredictedLabel"))
                .Fit(prepared);
            predictor = head;
            return vocabulary.Append(head);
        }

        /// <summary>
        /// stores the class order and calibration for the new model
        /// </summary>
        private ITransformer FinishTraining(
            ITransformer model, ITransformer predictor, IDataView train, bool logScores, double temperature = 1.0)
        {
            var schema = model.GetOutputSchema(train.Schema);
            VBuffer<ReadOnlyMemory<char>> names = default;
            schema["Label"].Annotations.GetValue("KeyValues", ref names);
            _classNames = names.DenseValues().Select(n => n.ToString()).ToArray();
            // publish the fitted pipeline and its matching feature predictor together after cancellation checks
            _model = model;
            _featurePredictor = predictor;
            _logScores = logScores;
            _temperature = temperature;
            return model;
        }

        /// <summary>
        /// sets the probability threshold used by PredictIsSpam
        /// </summary>
        public void SetThreshold(double threshold)
        {
            if (!double.IsFinite(threshold) || threshold < 0 || threshold > 1)
                throw new ArgumentOutOfRangeException(nameof(threshold), "Threshold must be finite and in [0,1]");
            _threshold = threshold;
        }

        /// <summary>
        /// returns the current probability threshold
        /// </summary>
        public double GetThreshold() => _threshold;

        /// <summary>
        /// classifies a message as spam when its probability reaches the threshold
        /// </summary>
        public bool PredictIsSpam(string text)
        {
            EnsureSms();
            ArgumentNullException.ThrowIfNull(text);

            // supply the label required by the input schema when scoring an unlabeled message
            var input = _ml.Data.LoadFromEnumerable(new[] { new TextualDataRow { Label = "ham", Text = text } });
            var scores = Transform(input).GetColumn<float[]>("Score").Single();
            return Probabilities(scores)[Array.IndexOf(_classNames, "spam")] >= _threshold;
        }

        /// <summary>
        /// evaluates the highest-scoring class and calculates log loss from class probabilities
        /// </summary>
        public MulticlassClassificationMetrics EvaluateModel(IDataView test) =>
            EvaluatePrepared(PrepareEvaluation(ReadScoredRows(test)));

        /// <summary>
        /// applies the threshold to the second sorted label, which is spam for SMS
        /// selects the highest-scoring class when no threshold is given
        /// </summary>
        public TextualModelEvaluation EvaluateAtThreshold(IDataView test, double? thresholdForSecondClass)
        {
            if (thresholdForSecondClass is double threshold)
            {
                EnsureTwoClasses();
                SetThreshold(threshold);
            }

            var rows = ReadScoredRows(test);
            var probabilities = PrepareEvaluation(rows);
            var native = EvaluatePrepared(probabilities);
            var decisions = thresholdForSecondClass is double cutoff
                ? EvaluatePrepared(ApplyThreshold(probabilities, cutoff))
                : native;

            return new TextualModelEvaluation(native, decisions, thresholdForSecondClass,
                _classNames.Length == 2 ? RankRows(rows, 1) : null,
                CollectObservations(rows, probabilities, thresholdForSecondClass));
        }

        /// <summary>
        /// records the decision, sampling unit and loss for each test message
        /// uses the probability of the actual class regardless of the threshold
        /// </summary>
        private TextualObservation[] CollectObservations(
            ScoredRow[] rows, EvaluationRow[] probabilities, double? cutoff)
        {
            var groups = IsSms ? new Dictionary<string, int>(StringComparer.Ordinal) : null;
            var observations = new TextualObservation[rows.Length];
            for (int i = 0; i < rows.Length; i++)
            {
                var row = probabilities[i];
                int actual = (int)row.Label;
                int predicted = cutoff.HasValue
                    ? (row.Score[1] >= cutoff.Value ? 1 : 0)
                    : Array.IndexOf(row.Score, row.Score.Max());

                int unit = i;
                if (groups != null)
                {
                    string key = TextualSmsTemplateGroups.TemplateKey(rows[i].Text);
                    if (!groups.TryGetValue(key, out unit))
                    {
                        unit = groups.Count;
                        groups.Add(key, unit);
                    }
                }

                double loss = TextualObservation.ProbabilityLoss(row.Score[actual]);
                observations[i] = new TextualObservation(actual, predicted, loss, unit);
            }
            return observations;
        }

        /// <summary>
        /// encodes threshold decisions separately for the ML.NET confusion matrix
        /// keeps the original probabilities for log loss
        /// </summary>
        private static EvaluationRow[] ApplyThreshold(EvaluationRow[] probabilities, double threshold)
        {
            return probabilities.Select(row =>
            {
                bool positive = row.Score[1] >= threshold;
                return new EvaluationRow
                {
                    Label = row.Label,
                    PredictedLabel = positive ? 1u : 0u,
                    Score = positive ? [0f, 1f] : [1f, 0f]
                };
            }).ToArray();
        }

        private EvaluationRow[] PrepareEvaluation(ScoredRow[] rows)
        {
            if (rows.Length == 0)
                throw new ArgumentException("The test set is empty");
            if (rows.Any(r => r.Label == 0 || r.Label > _classNames.Length))
                throw new ArgumentException("Test data contains a label absent from training");

            // convert one-based ML.NET keys to zero-based indices before loading the evaluation rows
            return rows.Select(r => new EvaluationRow
            {
                Label = r.Label - 1,
                PredictedLabel = r.PredictedLabelKey - 1,
                Score = Probabilities(r.Score)
            }).ToArray();
        }

        private MulticlassClassificationMetrics EvaluatePrepared(EvaluationRow[] evaluation)
        {
            var schema = SchemaDefinition.Create(typeof(EvaluationRow));
            var labelType = new KeyDataViewType(typeof(uint), (ulong)_classNames.Length);
            schema[nameof(EvaluationRow.Label)].ColumnType = labelType;
            schema[nameof(EvaluationRow.PredictedLabel)].ColumnType = labelType;
            schema[nameof(EvaluationRow.Score)].ColumnType =
                new VectorDataViewType(NumberDataViewType.Single, _classNames.Length);

            return _ml.MulticlassClassification.Evaluate(_ml.Data.LoadFromEnumerable(evaluation, schema));
        }

        /// <summary>
        /// returns raw pipeline scores before calibration
        /// </summary>
        public IDataView Transform(IDataView data) =>
            _model?.Transform(data) ?? throw new InvalidOperationException("Train the model first");

        /// <summary>
        /// pairs each spam probability with the actual message label
        /// </summary>
        public (float[] Probabilities, string[] Labels) GetSpamProbabilitiesAndLabels(IDataView test)
        {
            var (scores, labels) = GetSpamProbabilities(test);
            return (scores, labels.Select(spam => spam ? "spam" : "ham").ToArray());
        }

        /// <summary>
        /// returns spam probabilities and labels for threshold selection
        /// </summary>
        public (float[] Scores, bool[] Labels) GetSpamProbabilities(IDataView data)
        {
            EnsureSms();
            return RankRows(ReadScoredRows(data), Array.IndexOf(_classNames, "spam"), probability: true);
        }

        /// <summary>
        /// returns the probabilities of the second class for threshold selection
        /// </summary>
        public (float[] Scores, bool[] Labels) GetSecondClassProbabilities(IDataView data)
        {
            EnsureTwoClasses();
            return RankRows(ReadScoredRows(data), 1, probability: true);
        }

        private void EnsureTwoClasses()
        {
            if (_classNames.Length != 2)
                throw new InvalidOperationException("This operation requires a model trained on exactly two classes");
        }

        /// <summary>
        /// ranks Naive Bayes predictions by the difference in log scores
        /// avoids ties when probabilities round to zero or one
        /// </summary>
        private (float[] Scores, bool[] Labels) RankRows(ScoredRow[] rows, int target, bool probability = false)
        {
            var scores = new float[rows.Length];
            var labels = new bool[rows.Length];
            for (int i = 0; i < rows.Length; i++)
            {
                var row = rows[i];
                if (row.Label == 0 || row.Label > _classNames.Length)
                    throw new ArgumentException("Test data contains an unknown label");
                scores[i] = _logScores && !probability
                    ? row.Score[target] - row.Score[1 - target]
                    : Probabilities(row.Score)[target];
                labels[i] = row.Label == target + 1;
            }
            return (scores, labels);
        }

        /// <summary>
        /// reads the actual and predicted class keys together with the scores
        /// </summary>
        private ScoredRow[] ReadScoredRows(IDataView test)
        {
            var scored = Transform(test);
            var definition = SchemaDefinition.Create(typeof(ScoredRow));
            definition[nameof(ScoredRow.Label)].ColumnType = scored.Schema["Label"].Type;
            definition[nameof(ScoredRow.PredictedLabelKey)].ColumnType = scored.Schema["PredictedLabelKey"].Type;
            return _ml.Data.CreateEnumerable<ScoredRow>(scored, false, schemaDefinition: definition).ToArray();
        }

        /// <summary>
        /// normalizes class scores and applies temperature scaling to Naive Bayes log scores
        /// </summary>
        private float[] Probabilities(float[] scores)
        {
            if (scores.Length != _classNames.Length || scores.Any(s => !float.IsFinite(s)))
                throw new InvalidOperationException("The classifier returned invalid scores");

            // subtract the largest log score to prevent overflow in the exponential
            double maximum = scores.Max();
            var weights = scores
                .Select(score => _logScores
                    ? Math.Exp((score - maximum) / _temperature)
                    : Math.Max(0, (double)score))
                .ToArray();

            double sum = weights.Sum();
            if (sum <= 0)
                throw new InvalidOperationException("The classifier returned zero total probability");

            return weights.Select(weight => (float)(weight / sum)).ToArray();
        }

        /// <summary>
        /// checks for both SMS labels before reading the spam score
        /// </summary>
        private void EnsureSms()
        {
            if (_model == null)
                throw new InvalidOperationException("Train the model first");
            if (!IsSms)
                throw new InvalidOperationException("This operation requires ham and spam classes");
        }

        // read the one-based keys produced by ML.NET
        private sealed class ScoredRow
        {
            public string Text { get; set; } = "";
            public uint Label { get; set; }
            public uint PredictedLabelKey { get; set; }
            public float[] Score { get; set; } = [];
        }

        // use zero-based indices before converting the labels back to ML.NET keys
        private sealed class EvaluationRow
        {
            public uint Label { get; set; }
            public uint PredictedLabel { get; set; }
            public float[] Score { get; set; } = [];
        }
    }
}
