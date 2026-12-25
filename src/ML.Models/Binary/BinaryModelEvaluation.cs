using Microsoft.ML.Data;

namespace ML.Models
{
    /// <summary>
    /// stores test results at the decision threshold used for this evaluation
    /// </summary>
    public sealed class BinaryModelEvaluation
    {
        public double Threshold { get; }
        public SharedClassConfusionMatrix Counts { get; }
        public int TruePositives => Counts.TruePositives;
        public int FalsePositives => Counts.FalsePositives;
        public int TrueNegatives => Counts.TrueNegatives;
        public int FalseNegatives => Counts.FalseNegatives;

        // stores the raw scores in test order for ROC and precision-recall curves
        public IReadOnlyList<float> Scores { get; }
        public IReadOnlyList<bool> Labels { get; }

        /// <summary>
        /// stores ML.NET metrics for the default predictions before applying the selected threshold
        /// </summary>
        public BinaryClassificationMetrics NativeMetrics { get; }

        public double Accuracy => Counts.Accuracy ?? 0;

        // preserve the numeric model API, the presentation layer can distinguish undefined rates via Counts
        public double PositivePrecision => Counts.PositivePrecision ?? 0;
        public double PositiveRecall => Counts.PositiveRecall ?? 0;
        public double NegativePrecision => Counts.NegativePrecision ?? 0;
        public double NegativeRecall => Counts.NegativeRecall ?? 0;
        public double F1Score => Counts.F1;

        internal BinaryModelEvaluation(
            BinaryClassificationMetrics nativeMetrics,
            double threshold,
            float[] rawScores, float[] decisions, bool[] labels)
        {
            if (rawScores.Length != labels.Length || rawScores.Any(score => !float.IsFinite(score)))
                throw new ArgumentException("Each label requires a finite ranking score.");

            NativeMetrics = nativeMetrics;
            Threshold = threshold;
            Counts = SharedClassConfusionMatrix.AtThreshold(decisions, labels, threshold);
            Scores = Array.AsReadOnly(rawScores);
            Labels = Array.AsReadOnly(labels);
        }
    }
}
