using Microsoft.ML.Data;
using ML.Models;

namespace ML.Evaluation
{
    /// <summary>
    /// keeps test results separate from validation scores
    /// </summary>
    public abstract record ModelTrainingResult
    {
        public SharedClassPrecisionRecallData? PrecisionRecall { get; internal init; }
        public SharedClassValidationSummary? Validation { get; internal init; }
        public TestMetricIntervals? Intervals { get; internal init; }
        public IReadOnlyList<FeatureImportance> Importance { get; internal init; } = [];

        // use the second label for two-class text F1 and ranking curves
        public string FirstLabel { get; internal init; } = "Negative";
        public string SecondLabel { get; internal init; } = "Positive";
        public abstract string Target { get; }
        public abstract bool IsTwoClass { get; }
        public bool IsSms { get; internal init; }
        public bool UsesProbabilityThreshold { get; internal init; } = true;
        public abstract double F1 { get; }

        // Two-class charts use the same target as F1 and the precision-recall curve.
        public abstract SharedClassConfusionMatrix TestCounts { get; }

        public sealed record Binary(BinaryModelEvaluation Model, SharedClassRocData Roc) : ModelTrainingResult
        {
            public override bool IsTwoClass => true;
            public override string Target => "Positive outcome";
            public override SharedClassConfusionMatrix TestCounts => Model.Counts;
            public override double F1 => Model.F1Score;
        }

        public sealed record Textual : ModelTrainingResult
        {
            // use the selected cutoff for the confusion matrix and the original probabilities for log loss
            public MulticlassClassificationMetrics Metrics { get; }
            public double LogLoss { get; }
            public double ErrorLossShare { get; }
            public IReadOnlyList<string> ClassNames { get; internal init; } = [];
            public TextualSmsGainsData? SmsGains { get; }
            public SharedClassRocData? Roc { get; internal init; }

            internal Textual(TextualModelEvaluation evaluation, TextualSmsGainsData? gains)
            {
                Metrics = evaluation.DecisionMetrics;
                LogLoss = evaluation.LogLoss;
                // attribute the loss to the final decisions using the original class probabilities
                double totalLoss = evaluation.Observations.Sum(row => row.Loss);
                ErrorLossShare = totalLoss > 0
                    ? evaluation.Observations.Where(row => row.Actual != row.Predicted).Sum(row => row.Loss) / totalLoss
                    : 0;
                SmsGains = gains;
            }

            public override bool IsTwoClass => Metrics.ConfusionMatrix.Counts.Count == 2;
            public override string Target => SecondLabel;
            public override SharedClassConfusionMatrix TestCounts => SharedClassConfusionMatrix.FromTextualMetrics(Metrics, positiveClass: 1);
            public override double F1 => F1ScoreCalculator.FromTextualMetrics(Metrics);
        }
    }
}
