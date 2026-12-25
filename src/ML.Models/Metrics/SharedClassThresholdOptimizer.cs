namespace ML.Models
{
    /// <summary>
    /// selects a decision threshold from validation scores and labels
    /// </summary>
    public static class SharedClassThresholdOptimizer
    {
        public sealed record Selection(double Threshold, double F1, bool PrecisionTargetMet);

        /// <summary>
        /// returns 0.5 for probabilities and zero for raw perceptron scores
        /// </summary>
        public static double ReferenceThreshold(bool probabilities) => probabilities ? 0.5 : 0;

        /// <summary>
        /// maximizes F1 among thresholds that meet the minimum precision
        /// breaks ties by distance to the reference and keeps it if no threshold qualifies
        /// </summary>
        public static Selection Select(
            IReadOnlyList<float> scores,
            IReadOnlyList<bool> labels,
            bool probabilities,
            double? minimumPrecision = null)
        {
            var ranking = new SharedClassScoreRanking(scores, labels);
            if (probabilities && scores.Any(score => score < 0 || score > 1))
                throw new ArgumentException("Probabilities must be between 0 and 1.", nameof(scores));
            if (minimumPrecision is double floor && (!double.IsFinite(floor) || floor < 0 || floor > 1))
                throw new ArgumentOutOfRangeException(nameof(minimumPrecision));
            if (ranking.Positives == 0 || ranking.Negatives == 0)
                throw new ArgumentException("Validation data must contain both positive and negative labels.");

            // keep the reference as a candidate even when it falls between two scores
            double reference = ReferenceThreshold(probabilities);
            var baseline = SharedClassConfusionMatrix.AtThreshold(scores, labels, reference);
            var best = new Selection(reference, baseline.F1,
                minimumPrecision == null || baseline.PositivePrecision >= minimumPrecision);

            foreach (var (reviewed, hits, candidate) in ranking.Steps())
            {
                if (minimumPrecision.HasValue && (double)hits / reviewed < minimumPrecision.Value)
                    continue;

                double f1 = F1ScoreCalculator.FromCounts(hits, reviewed, ranking.Positives);
                bool closerOnTie = f1 == best.F1 &&
                    Math.Abs(candidate - reference) < Math.Abs(best.Threshold - reference);

                if (!best.PrecisionTargetMet || f1 > best.F1 || closerOnTie)
                    best = new Selection(candidate, f1, true);
            }

            return best;
        }
    }
}
