using Microsoft.ML.Data;

namespace ML.Models
{
    /// <summary>
    /// reads the confusion matrix counts for the selected positive class
    /// </summary>
    public readonly record struct SharedClassConfusionMatrix(
        int TruePositives,
        int FalseNegatives,
        int FalsePositives,
        int TrueNegatives)
    {
        public int Correct => TruePositives + TrueNegatives;
        public int Incorrect => FalsePositives + FalseNegatives;
        public int Total => Correct + Incorrect;
        public double? Accuracy => Rate(Correct, Total);

        public int ActualPositives => TruePositives + FalseNegatives;
        public int PredictedPositives => TruePositives + FalsePositives;
        public int ActualNegatives => TrueNegatives + FalsePositives;
        public int PredictedNegatives => TrueNegatives + FalseNegatives;

        // missing denominator has a different meaning from an observed rate of zero
        public double? PositivePrecision => Rate(TruePositives, PredictedPositives);
        public double? NegativePrecision => Rate(TrueNegatives, PredictedNegatives);
        public double? PositiveRecall => Rate(TruePositives, ActualPositives);
        public double? NegativeRecall => Rate(TrueNegatives, ActualNegatives);
        public double? FalsePositiveRate => Rate(FalsePositives, ActualNegatives);
        public double? FalseNegativeRate => Rate(FalseNegatives, ActualPositives);
        public double F1 => F1ScoreCalculator.FromCounts(TruePositives, PredictedPositives, ActualPositives);

        private static double? Rate(int hits, int total) => total == 0 ? null : (double)hits / total;

        public static SharedClassConfusionMatrix operator +(SharedClassConfusionMatrix a, SharedClassConfusionMatrix b) =>
            new(a.TruePositives + b.TruePositives, a.FalseNegatives + b.FalseNegatives,
                a.FalsePositives + b.FalsePositives, a.TrueNegatives + b.TrueNegatives);

        /// <summary>
        /// applies the same inclusive threshold during validation, testing and feature shuffling
        /// </summary>
        public static SharedClassConfusionMatrix AtThreshold(
            IReadOnlyList<float> scores, IReadOnlyList<bool> labels, double threshold)
        {
            ArgumentNullException.ThrowIfNull(scores);
            ArgumentNullException.ThrowIfNull(labels);
            if (scores.Count != labels.Count)
                throw new ArgumentException("Each score requires one label.");
            if (!double.IsFinite(threshold))
                throw new ArgumentOutOfRangeException(nameof(threshold));

            int tp = 0, fn = 0, fp = 0, tn = 0;
            for (int i = 0; i < scores.Count; i++)
            {
                float score = scores[i];
                if (!float.IsFinite(score))
                    throw new ArgumentException("Prediction scores must be finite.", nameof(scores));
                if (labels[i])
                {
                    if (score >= threshold) tp++;
                    else fn++;
                }
                else
                {
                    if (score >= threshold) fp++;
                    else tn++;
                }
            }

            return new(tp, fn, fp, tn);
        }

        /// <summary>
        /// checks that both classes have actual observations
        /// reads actual labels by row and predicted labels by column
        /// </summary>
        public static SharedClassConfusionMatrix FromTextualMetrics(
            MulticlassClassificationMetrics metrics,
            int positiveClass)
        {
            ArgumentNullException.ThrowIfNull(metrics);
            if (positiveClass is not (0 or 1))
                throw new ArgumentOutOfRangeException(nameof(positiveClass));

            var counts = metrics.ConfusionMatrix.Counts;
            if (counts.Count != 2 || counts.Any(row => row.Count != 2))
            {
                throw new ArgumentException(
                    "This comparison requires exactly two classes. Check the labels in the CSV file.");
            }

            if (counts.Any(row => row.Sum() <= 0))
                throw new ArgumentException("The test set must contain examples of both classes.");

            int negativeClass = 1 - positiveClass;
            return new SharedClassConfusionMatrix(
                TruePositives: (int)counts[positiveClass][positiveClass],
                FalseNegatives: (int)counts[positiveClass][negativeClass],
                FalsePositives: (int)counts[negativeClass][positiveClass],
                TrueNegatives: (int)counts[negativeClass][negativeClass]);
        }
    }
}
