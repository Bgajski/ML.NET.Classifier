using ML.Models;

namespace ML.Evaluation
{
    /// <summary>
    /// stores the counts used to calculate precision, recall and F1
    /// </summary>
    public sealed record SharedClassPrecisionRecallPoint(int Hits, int Predictions, int Positives)
    {
        public double Recall => (double)Hits / Positives;
        public double Precision => (double)Hits / Predictions;
        public double F1 => F1ScoreCalculator.FromCounts(Hits, Predictions, Positives);
    }

    /// <summary>
    /// calculates precision and recall at each distinct test score
    /// </summary>
    public sealed class SharedClassPrecisionRecallData
    {
        private readonly Dictionary<SharedClassPrecisionRecallPoint, float> _cutoffs;

        public IReadOnlyList<SharedClassPrecisionRecallPoint> Points { get; }
        public double AveragePrecision { get; }
        public int Positives => Points[^1].Positives;
        public int Total => Points[^1].Predictions;
        public double Baseline => (double)Positives / Total;

        private SharedClassPrecisionRecallData(
            List<SharedClassPrecisionRecallPoint> points,
            Dictionary<SharedClassPrecisionRecallPoint, float> cutoffs,
            double averagePrecision)
        {
            _cutoffs = cutoffs;
            Points = points.AsReadOnly();
            AveragePrecision = averagePrecision;
        }

        /// <summary>
        /// returns the observed ranking score, which can differ from the decision threshold
        /// </summary>
        public float? CutoffAt(SharedClassPrecisionRecallPoint point) =>
            _cutoffs.TryGetValue(point, out float score) ? score : null;

        /// <summary>
        /// returns the model result or null when no predictions belong to the target class
        /// </summary>
        public SharedClassPrecisionRecallPoint? OperatingPoint(int truePositives, int falsePositives)
        {
            if (truePositives < 0 || truePositives > Positives)
                throw new ArgumentOutOfRangeException(nameof(truePositives));
            if (falsePositives < 0 || falsePositives > Total - Positives)
                throw new ArgumentOutOfRangeException(nameof(falsePositives));
            int predictions = truePositives + falsePositives;
            return predictions == 0 ? null : new SharedClassPrecisionRecallPoint(truePositives, predictions, Positives);
        }

        /// <summary>
        /// weights precision by the increase in recall at each cutoff
        /// assigns zero weight to groups containing only false positives
        /// </summary>
        public static SharedClassPrecisionRecallData Calculate(IReadOnlyList<float> scores, IReadOnlyList<bool> labels)
        {
            var ranking = new SharedClassScoreRanking(scores, labels);
            if (ranking.Positives == 0 || ranking.Negatives == 0)
                throw new ArgumentException("The precision-recall curve requires both classes.", nameof(labels));

            var points = new List<SharedClassPrecisionRecallPoint>();
            var cutoffs = new Dictionary<SharedClassPrecisionRecallPoint, float>();
            int previousHits = 0;
            double weightedPrecision = 0;
            foreach (var (reviewed, hits, score) in ranking.Steps())
            {
                var point = new SharedClassPrecisionRecallPoint(hits, reviewed, ranking.Positives);
                points.Add(point);
                cutoffs.Add(point, score);
                weightedPrecision += (hits - previousHits) * point.Precision;
                previousHits = hits;
            }

            return new SharedClassPrecisionRecallData(points, cutoffs, weightedPrecision / ranking.Positives);
        }
    }
}
