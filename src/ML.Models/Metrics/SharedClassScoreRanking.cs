namespace ML.Models
{
    /// <summary>
    /// groups equal scores for threshold selection and ranking curves
    /// the order of ties in the CSV cannot affect a cutoff
    /// </summary>
    public sealed class SharedClassScoreRanking
    {
        private readonly IReadOnlyList<float> _scores;
        private readonly IReadOnlyList<bool> _labels;

        public int Total => _labels.Count;
        public int Positives { get; }
        public int Negatives => Total - Positives;

        public SharedClassScoreRanking(IReadOnlyList<float> scores, IReadOnlyList<bool> labels)
        {
            ArgumentNullException.ThrowIfNull(scores);
            ArgumentNullException.ThrowIfNull(labels);

            if (scores.Count == 0 || scores.Count != labels.Count)
                throw new ArgumentException("Scores and labels must have the same nonzero length.");
            if (scores.Any(score => !float.IsFinite(score)))
                throw new ArgumentException("Prediction scores must be finite.", nameof(scores));

            _scores = scores;
            _labels = labels;
            Positives = labels.Count(label => label);
        }

        /// <summary>
        /// returns cumulative counts and target hits at each distinct cutoff
        /// </summary>
        public IEnumerable<(int Reviewed, int Hits, float Score)> Steps()
        {
            var order = Enumerable.Range(0, Total).OrderByDescending(index => _scores[index]);
            int[] indices = [.. order];

            int reviewed = 0;
            int hits = 0;
            while (reviewed < Total)
            {
                float threshold = _scores[indices[reviewed]];
                do
                {
                    if (_labels[indices[reviewed]])
                        hits++;

                    reviewed++;
                }
                while (reviewed < Total && _scores[indices[reviewed]] == threshold);

                yield return (reviewed, hits, threshold);
            }
        }
    }
}
