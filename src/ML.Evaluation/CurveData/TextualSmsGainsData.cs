using ML.Models;

namespace ML.Evaluation
{
    /// <summary>
    /// keeps the counts behind a point so the chart, table and hover cards use the same review
    /// </summary>
    public readonly record struct TextualSmsGainPoint(int Inspected, int Total, int Found, int ClassSize)
    {
        public double Population => (double)Inspected / Total;
        public double Gain => (double)Found / ClassSize;
        public double Expected => Population * ClassSize;
        public double? Lift => Inspected == 0 ? null : Gain / Population;
    }

    /// <summary>
    /// stores the fraction of ham and spam found at each score cutoff
    /// </summary>
    public sealed record TextualSmsGainsData(
        IReadOnlyList<TextualSmsGainPoint> Ham,
        IReadOnlyList<TextualSmsGainPoint> Spam)
    {
        /// <summary>
        /// selects the last complete score group within the first 10% of messages
        /// includes the entire first group if it exceeds 10%
        /// </summary>
        public TextualSmsGainPoint SpamReview()
        {
            if (Spam.Count < 2)
                throw new InvalidOperationException("The gains curve needs at least one group of scores.");

            int index = 1;
            while (index + 1 < Spam.Count && Spam[index + 1].Population <= 0.10)
                index++;
            return Spam[index];
        }

        public static TextualSmsGainsData Calculate(float[] scores, bool[] spamLabels)
        {
            var spam = CalculatePoints(scores, spamLabels);

            // rank ham by increasing spam score
            var ham = CalculatePoints(
                scores.Select(score => -score).ToArray(),
                spamLabels.Select(isSpam => !isSpam).ToArray());

            return new TextualSmsGainsData(ham.AsReadOnly(), spam.AsReadOnly());
        }

        private static List<TextualSmsGainPoint> CalculatePoints(float[] scores, bool[] labels)
        {
            var ranking = new SharedClassScoreRanking(scores, labels);
            if (ranking.Positives == 0)
                throw new ArgumentException("Cumulative gains require a positive example.", nameof(labels));

            var points = new List<TextualSmsGainPoint> { new(0, ranking.Total, 0, ranking.Positives) };
            foreach (var (reviewed, hits, _) in ranking.Steps())
                points.Add(new(reviewed, ranking.Total, hits, ranking.Positives));

            return points;
        }
    }
}
