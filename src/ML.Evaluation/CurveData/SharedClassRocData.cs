using ML.Models;

namespace ML.Evaluation
{
    /// <summary>
    /// calculates ROC points and AUC from ranked test scores
    /// </summary>
    public sealed record SharedClassRocData(IReadOnlyList<(double Fpr, double Tpr)> Points, double Auc)
    {
        private IReadOnlyList<float> Cutoffs { get; init; } = [];

        /// <summary>
        /// returns the measured cutoff when available, excluding the origin
        /// </summary>
        public float? CutoffAt(int index) =>
            index > 0 && index <= Cutoffs.Count ? Cutoffs[index - 1] : null;

        public static SharedClassRocData Calculate(IEnumerable<float> scores, IEnumerable<bool> labels)
        {
            ArgumentNullException.ThrowIfNull(scores);
            ArgumentNullException.ThrowIfNull(labels);

            var ranking = new SharedClassScoreRanking(scores.ToArray(), labels.ToArray());
            if (ranking.Positives == 0 || ranking.Negatives == 0)
                throw new ArgumentException("ROC requires both positive and negative labels.");

            // start above the highest score so no records are predicted positive
            var points = new List<(double Fpr, double Tpr)> { (0, 0) };
            var cutoffs = new List<float>();
            double auc = 0;
            foreach (var (reviewed, hits, score) in ranking.Steps())
            {
                double fpr = (double)(reviewed - hits) / ranking.Negatives;
                double tpr = (double)hits / ranking.Positives;

                // add the trapezoid between consecutive false positive rates
                var previous = points[^1];
                auc += (fpr - previous.Fpr) * (tpr + previous.Tpr) * 0.5;
                points.Add((fpr, tpr));
                cutoffs.Add(score);
            }

            return new SharedClassRocData(points.AsReadOnly(), auc) { Cutoffs = cutoffs.AsReadOnly() };
        }
    }
}
