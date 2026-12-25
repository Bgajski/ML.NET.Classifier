using System.Runtime.CompilerServices;
using ML.Data;
using ML.Evaluation;
using ML.Models;

namespace ML.WinForms.Presentation
{
    /// <summary>
    /// describes each classifier and formats its test metrics
    /// </summary>
    internal static class ModelDescription
    {
        // the first entry is the default selection for the dataset
        internal static string[] AvailableModels(DataSetKind kind) => kind switch
        {
            DataSetKind.Binary => [ClassifierNames.LogisticRegression, ClassifierNames.AveragedPerceptron],
            DataSetKind.Textual => [ClassifierNames.FastForest, ClassifierNames.NaiveBayes],
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };

        public static Explanation GetDescription(
            string algorithmName, ModelTrainingResult? result = null, bool smsPreview = false) => algorithmName switch
        {
            ClassifierNames.LogisticRegression => Explanation.ForModel(
                "gives each class equal total weight and estimates a coefficient for each measurement.",
                "applies the logistic function to the weighted sum plus the intercept to estimate a probability. A probability at or above the threshold gives a positive prediction."),

            ClassifierNames.AveragedPerceptron => Explanation.ForModel(
                "adjusts the weights and bias when a record is misclassified or too close to the decision boundary.",
                "uses the averaged weights and bias to compute a score. A score at or above the threshold gives a positive prediction."),

            ClassifierNames.FastForest => Explanation.ForModel(
                "builds a forest of decision trees for each class. The trees split messages by words, word pairs and character patterns.",
                "combines the tree scores to estimate class probabilities. " + TextDecision(result, smsPreview)),

            ClassifierNames.NaiveBayes => Explanation.ForModel(
                "balances the classes by repeating messages from smaller classes, then counts how often each pattern occurs in each class.",
                "estimates class probabilities from the presence or absence of patterns, assuming independence within each class. " +
                TextDecision(result, smsPreview)),

            _ => throw new SwitchExpressionException(unmatchedValue: algorithmName)
        };

        private static string TextDecision(ModelTrainingResult? result, bool smsPreview)
        {
            if (result is { Validation: null })
                return "The model selects the class with the highest score.";
            if (result?.IsSms ?? smsPreview)
                return "The filter flags a message as spam when its spam probability meets or exceeds the selected threshold.";
            if (result != null)
                return $"The model predicts “{result.SecondLabel}” when its probability meets or exceeds the selected threshold.";
            return "The model uses a validation threshold when available. Otherwise, it selects the highest-scoring class.";
        }

        /// <summary>
        /// uses the predictions at the selected threshold for all four metrics
        /// </summary>
        public static IReadOnlyList<MetricRow> GetBinaryMetrics(BinaryModelEvaluation result) =>
        [
            new("Accuracy", $"{result.Accuracy:P2}",
                "Accuracy measures how often the predicted class matches the actual class.",
                "Share of test records classified correctly."),
            new("Precision", MetricRow.FormatRate(result.Counts.PositivePrecision),
                "The proportion of positive predictions that are correct.",
                "True positives among positive predictions."),
            new("Recall", MetricRow.FormatRate(result.Counts.PositiveRecall),
                "The proportion of actual positive cases classified correctly.",
                "True positives among actual positives."),
            F1Row(result.F1Score)
        ];

        private static MetricRow F1Row(double value, string? target = null) =>
            new("F1 score", $"{value:P2}",
                $"The harmonic mean of precision and recall for {target ?? "positive cases"}. " +
                "The score accounts for false positives and false negatives.",
                target == null ? "Harmonic mean of precision and recall." : $"Precision and recall for {target}.");

        public static IReadOnlyList<MetricRow> GetTextualMetrics(ModelTrainingResult.Textual result) =>
        [
            new("Macro accuracy", $"{result.Metrics.MacroAccuracy:P2}",
                "Mean recall with equal weight for each class.",
                "Average recall across all classes."),
            new("Micro accuracy", $"{result.Metrics.MicroAccuracy:P2}",
                "Proportion of messages classified correctly, with equal weight for each message.",
                "Share of messages classified correctly."),
            new("Log loss", $"{result.LogLoss:F4}",
                "Log loss averages the negative log of the probability assigned to the correct class. " +
                "The largest penalties occur when that probability is close to zero.",
                "Measures the quality of predicted probabilities."),
            !result.IsTwoClass
                ? new("Macro F1", $"{result.F1:P2}",
                    "The mean of the per-class F1 scores. Each class counts equally.",
                    "Average F1 score across all classes.")
                : F1Row(result.F1, result.Target)
        ];
    }
}
