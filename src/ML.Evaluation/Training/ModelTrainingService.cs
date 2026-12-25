using Microsoft.ML;
using ML.DataPreparation;
using ML.Models;

namespace ML.Evaluation
{
    /// <summary>
    /// trains and evaluates the selected classifier on the calling thread
    /// </summary>
    public static class ModelTrainingService
    {
        /// <summary>
        /// reports training progress and returns results only after evaluation completes
        /// </summary>
        public static ModelTrainingResult Train(
            string algorithm,
            IDataView trainingData,
            IDataView testData,
            IProgress<string>? progress = null,
            IReadOnlyList<string>? featureNames = null,
            CancellationToken cancellationToken = default)
        {
            void ReportStage(string message)
            {
                cancellationToken.ThrowIfCancellationRequested();
                progress?.Report(message);
                cancellationToken.ThrowIfCancellationRequested();
            }

            ReportStage("Preparing training data");
            var context = new MLContext(seed: 42);
            ModelTrainingResult result = algorithm switch
            {
                ClassifierNames.LogisticRegression or ClassifierNames.AveragedPerceptron => TrainBinary(
                    algorithm, context, trainingData, testData, ReportStage, featureNames, cancellationToken),
                ClassifierNames.FastForest or ClassifierNames.NaiveBayes => TrainTextual(
                    algorithm, context, trainingData, testData, ReportStage, cancellationToken),
                _ => throw new InvalidOperationException($"Unrecognized algorithm: {algorithm}")
            };

            cancellationToken.ThrowIfCancellationRequested();
            return result;
        }

        /// <summary>
        /// selects the numeric decision threshold using five folds or a single validation split
        /// </summary>
        private static ModelTrainingResult.Binary TrainBinary(
            string algorithm,
            MLContext context,
            IDataView development,
            IDataView test,
            Action<string> stage,
            IReadOnlyList<string>? featureNames,
            CancellationToken token)
        {
            BinaryClassificationModel Fit(IDataView train)
            {
                token.ThrowIfCancellationRequested();
                var model = new BinaryClassificationModel(new MLContext(seed: 42));
                if (algorithm == ClassifierNames.LogisticRegression)
                    model.TrainLogisticRegression(train);
                else
                    model.TrainAveragedPerceptron(train);

                token.ThrowIfCancellationRequested();
                return model;
            }

            bool probabilities = algorithm == ClassifierNames.LogisticRegression;
            (float[] Scores, bool[] Labels) Score(StratifiedValidationFolds.Fold fold) =>
                Fit(fold.Training).GetDecisionScores(fold.Validation);

            // choose the cutoff on inner folds so the outer fold can evaluate it independently
            double? InnerCutoff(IDataView training) =>
                SharedClassCrossValidation.Evaluate(
                    StratifiedValidationFolds.Binary(context, training, token), Score, probabilities, null,
                    _ => token.ThrowIfCancellationRequested())?.Threshold;

            var summary = SharedClassCrossValidation.Evaluate(
                StratifiedValidationFolds.Binary(context, development, token), Score, probabilities, null,
                stage, InnerCutoff);

            BinaryClassificationModel finalModel;
            if (summary != null)
            {
                // refit on all development rows using the selected threshold
                stage($"Refitting {algorithm}");
                finalModel = Fit(development);
                finalModel.SetThreshold(summary.Threshold);
            }
            else
            {
                var (train, validation) = BinaryDataPreparation.SplitBinaryData(
                    context, development, 0.20, 42, "Training/validation split", token: token);

                stage($"Training {algorithm}");
                finalModel = Fit(train);

                stage("Optimizing decision threshold");
                finalModel.OptimizeThresholdByF1(validation);
            }

            stage("Evaluating model performance");
            var evaluation = finalModel.EvaluateAtThreshold(test);

            stage("Preparing the ROC curve");
            var roc = SharedClassRocData.Calculate(evaluation.Scores, evaluation.Labels);

            stage("Measuring feature importance");
            var importance = PermutationImportance.Binary(
                context, finalModel, test, featureNames, evaluation.F1Score, token);
            stage("Preparing the precision-recall curve");
            return new ModelTrainingResult.Binary(evaluation, roc)
            {
                UsesProbabilityThreshold = probabilities,
                Intervals = TestMetricIntervals.Binary(evaluation),
                Importance = importance,
                Validation = summary,
                PrecisionRecall = SharedClassPrecisionRecallData.Calculate(evaluation.Scores, evaluation.Labels)
            };
        }

        /// <summary>
        /// tunes the second class threshold when five folds are available
        /// selects the class with the highest score for small or multiclass datasets
        /// </summary>
        private static ModelTrainingResult.Textual TrainTextual(
            string algorithm,
            MLContext context,
            IDataView development,
            IDataView test,
            Action<string> stage,
            CancellationToken token)
        {
            TextualClassificationModel Fit(IDataView train)
            {
                var model = new TextualClassificationModel(new MLContext(seed: 42));
                if (algorithm == ClassifierNames.FastForest)
                    model.TrainFastForest(train, token);
                else
                    model.TrainNaiveBayes(train, token);

                return model;
            }

            var classes = TextualDataPreparation.ValidateSplit(context, development, test);
            bool isSms = classes.SetEquals(["ham", "spam"]);
            var summary = SharedClassCrossValidation.Evaluate(
                StratifiedValidationFolds.Textual(context, development, token),
                fold => Fit(fold.Training).GetSecondClassProbabilities(fold.Validation),
                probabilities: true,
                minimumPrecision: isSms ? SharedClassCrossValidation.SpamPrecisionFloor : null,
                stage: stage);

            stage(summary == null ? $"Training {algorithm}" : $"Refitting {algorithm}");
            var finalModel = Fit(development);

            stage("Evaluating model performance");
            var evaluation = finalModel.EvaluateAtThreshold(test, summary?.Threshold);

            stage("Estimating confidence intervals");
            var intervals = TestMetricIntervals.Textual(evaluation, token);
            stage("Measuring feature importance");
            var importance = finalModel.MeasureImportance(development, test, evaluation, token);

            // return the summary without a ranking for multiclass text data
            if (evaluation.Ranking is not { } target)
                return new ModelTrainingResult.Textual(evaluation, null)
                {
                    ClassNames = finalModel.ClassNames,
                    Intervals = intervals,
                    Importance = importance
                };

            TextualSmsGainsData? gains = null;
            if (isSms)
            {
                stage("Preparing cumulative gains");
                gains = TextualSmsGainsData.Calculate([.. target.Scores], [.. target.Labels]);
            }

            stage("Preparing the precision-recall curve");
            var (scores, labels) = target;
            var names = finalModel.ClassNames;
            return new ModelTrainingResult.Textual(evaluation, gains)
            {
                Intervals = intervals,
                Importance = importance,
                Validation = summary,
                ClassNames = names,
                IsSms = isSms,
                FirstLabel = isSms ? "Ham" : names[0],
                SecondLabel = isSms ? "Spam" : names[1],
                Roc = isSms ? null : SharedClassRocData.Calculate(scores, labels),
                PrecisionRecall = SharedClassPrecisionRecallData.Calculate(scores, labels)
            };
        }
    }
}
