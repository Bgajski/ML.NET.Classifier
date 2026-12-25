using ML.Models;

namespace ML.Evaluation
{
    /// <summary>
    /// estimates 95% confidence intervals from the test predictions without refitting the model
    /// </summary>
    public sealed class TestMetricIntervals
    {
        public sealed record Range(double Lower, double Upper, bool IsLoss = false);

        private const double Z = 1.959963984540054;
        private const int Resamples = 2000;
        public IReadOnlyList<Range?> Bounds { get; }

        private TestMetricIntervals(params Range?[] bounds) => Bounds = Array.AsReadOnly(bounds);

        internal static TestMetricIntervals Binary(BinaryModelEvaluation evaluation)
        {
            var counts = evaluation.Counts;

            // convert the Wilson bounds for the Jaccard index to F1 using F1 = 2J / (1 + J)
            static double F1(double overlap) => 2 * overlap / (1 + overlap);
            var overlap = Wilson(counts.TruePositives, counts.TruePositives + counts.Incorrect);

            return new TestMetricIntervals(
                Wilson(counts.Correct, counts.Total),
                Wilson(counts.TruePositives, counts.PredictedPositives),
                Wilson(counts.TruePositives, counts.ActualPositives),
                overlap == null ? null : new Range(F1(overlap.Lower), F1(overlap.Upper)));
        }

        private static Range? Wilson(int hits, int total)
        {
            if (total == 0)
                return null;

            double p = (double)hits / total;
            double adjustment = Z * Z / total;
            double center = (p + adjustment / 2) / (1 + adjustment);
            double radius = Z * Math.Sqrt((p * (1 - p) + adjustment / 4) / total) / (1 + adjustment);
            return new Range(hits == 0 ? 0 : center - radius, hits == total ? 1 : center + radius);
        }

        internal static TestMetricIntervals Textual(TextualModelEvaluation evaluation, CancellationToken token) =>
            Textual(evaluation.Observations, evaluation.DecisionMetrics.ConfusionMatrix.Counts.Count, token);

        /// <summary>
        /// resamples whole SMS templates or individual rows for other text datasets
        /// uses the same bootstrap sample for all four metrics
        /// </summary>
        private static TestMetricIntervals Textual(
            IReadOnlyList<TextualObservation> rows, int classes, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            var units = rows.GroupBy(row => row.SamplingUnit).Select(group => group.ToArray()).ToArray();
            if (units.Length < 2)
                return new TestMetricIntervals(null, null, null, null);

            var macro = new List<double>(Resamples);
            var micro = new List<double>(Resamples);
            var loss = new List<double>(Resamples);
            var f1 = new List<double>(Resamples);
            var random = new Random(42);
            var actual = new int[classes];
            var predicted = new int[classes];
            var hits = new int[classes];

            for (int repeat = 0; repeat < Resamples; repeat++)
            {
                token.ThrowIfCancellationRequested();
                Array.Clear(actual);
                Array.Clear(predicted);
                Array.Clear(hits);
                int correct = 0;
                int total = 0;
                double totalLoss = 0;

                for (int draw = 0; draw < units.Length; draw++)
                {
                    foreach (var row in units[random.Next(units.Length)])
                    {
                        actual[row.Actual]++;
                        predicted[row.Predicted]++;
                        if (row.Actual == row.Predicted)
                        {
                            correct++;
                            hits[row.Actual]++;
                        }

                        total++;
                        totalLoss += row.Loss;
                    }
                }

                micro.Add((double)correct / total);
                loss.Add(totalLoss / total);

                // skip macro accuracy and F1 if a class is missing from this sample
                if (Array.IndexOf(actual, 0) >= 0)
                    continue;

                double recallSum = 0;
                double f1Sum = 0;
                for (int c = 0; c < classes; c++)
                {
                    recallSum += (double)hits[c] / actual[c];
                    f1Sum += F1ScoreCalculator.FromCounts(hits[c], predicted[c], actual[c]);
                }
                macro.Add(recallSum / classes);
                f1.Add(classes == 2
                    ? F1ScoreCalculator.FromCounts(hits[1], predicted[1], actual[1])
                    : f1Sum / classes);
            }

            return new TestMetricIntervals(Percentiles(macro), Percentiles(micro), Percentiles(loss, true), Percentiles(f1));
        }

        private static Range? Percentiles(List<double> values, bool isLoss = false)
        {
            // require valid estimates in at least 95% of the bootstrap samples
            if (values.Count < Resamples * 0.95)
                return null;

            values.Sort();
            double Quantile(double fraction)
            {
                double position = fraction * (values.Count - 1);
                int left = (int)position;
                return values[left] + (position - left) * (values[left + 1] - values[left]);
            }

            double lower = Quantile(0.025);
            double upper = Quantile(0.975);
            return upper - lower > 1e-12 ? new Range(lower, upper, isLoss) : null;
        }
    }
}
