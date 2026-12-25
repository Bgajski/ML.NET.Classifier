using Microsoft.ML.Data;

namespace ML.Models
{
    /// <summary>
    /// calculates F1 for threshold selection and evaluation
    /// returns zero when there are no true positives
    /// </summary>
    public static class F1ScoreCalculator
    {
        /// <summary>
        /// calculates F1 from counts before rounding precision and recall
        /// </summary>
        public static double FromCounts(
            double truePositives,
            double predictedPositives,
            double actualPositives)
        {
            double total = predictedPositives + actualPositives;
            return total > 0 ? 2 * truePositives / total : 0;
        }

        /// <summary>
        /// calculates the harmonic mean of precision and recall
        /// </summary>
        public static double FromPrecisionRecall(double precision, double recall)
        {
            double total = precision + recall;
            return total > 0 ? 2 * precision * recall / total : 0;
        }

        /// <summary>
        /// uses the second sorted label for binary F1, which is spam in the SMS dataset
        /// averages the class scores for multiclass data
        /// </summary>
        public static double FromTextualMetrics(MulticlassClassificationMetrics metrics)
        {
            ArgumentNullException.ThrowIfNull(metrics);
            var counts = metrics.ConfusionMatrix.Counts;

            double ScoreForClass(int index)
            {
                // read actual classes by row and predicted classes by column
                double actual = counts[index].Sum();
                double predicted = counts.Sum(row => row[index]);
                return FromCounts(counts[index][index], predicted, actual);
            }

            return counts.Count == 2
                ? ScoreForClass(1)
                : Enumerable.Range(0, counts.Count).Average(ScoreForClass);
        }
    }
}
