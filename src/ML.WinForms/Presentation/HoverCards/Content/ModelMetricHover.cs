using ML.Evaluation;
using ML.Models;

namespace ML.WinForms.Presentation.HoverCards
{
    /// <summary>
    /// builds a shared explanation for each metric and its value
    /// </summary>
    internal static class ModelMetricHover
    {
        private static string Ratio(int hits, int total) => $"{hits:N0} / {total:N0}";

        /// <summary>
        /// uses predicted positives for precision and actual positives for recall
        /// marks rates with a zero denominator as undefined
        /// </summary>
        internal static PerformanceHover[] Binary(SharedClassConfusionMatrix counts, TestMetricIntervals? intervals = null)
        {
            var (tp, fn, fp, _) = counts;
            int total = counts.Total;
            int predicted = counts.PredictedPositives;
            int actual = counts.ActualPositives;
            var precision = predicted == 0
                ? new PerformanceHover(MetricId.Precision, "Precision", InterfaceTheme.Precision,
                    "The model made no positive predictions. Precision is undefined because no alerts could be checked.",
                    new PerformanceHoverRow("Positive precision", "Undefined"))
                : new PerformanceHover(MetricId.Precision, "Precision", InterfaceTheme.Precision,
                    MetricResultNotes.ClassRate(counts, 0),
                    new("Positive precision", MetricRow.FormatRate(counts.PositivePrecision)),
                    new("Correct / predicted", Ratio(tp, predicted)),
                    new("False alarms", $"{fp:N0}"));
            var recall = actual == 0
                ? new PerformanceHover(MetricId.Recall, "Recall", InterfaceTheme.Recall,
                    "The test contained no positive cases. Recall is undefined because there were no positives to detect.",
                    new PerformanceHoverRow("Positive recall", "Undefined"))
                : new PerformanceHover(MetricId.Recall, "Recall", InterfaceTheme.Recall,
                    MetricResultNotes.ClassRate(counts, 1),
                    new("Positive recall", MetricRow.FormatRate(counts.PositiveRecall)),
                    new("Found / actual", Ratio(tp, actual)),
                    new("Missed positives", $"{fn:N0}"));

            return WithIntervals(
            [
                new(MetricId.Accuracy, "Accuracy", InterfaceTheme.Accuracy,
                    MetricResultNotes.BinaryAccuracy(counts),
                    new("Overall accuracy", MetricRow.FormatRate(counts.Accuracy)),
                    new("Correct / tested", Ratio(counts.Correct, total)),
                    new("Incorrect predictions", $"{counts.Incorrect:N0}")),
                precision,
                recall,
                F1(counts, "Positive")
            ], intervals);
        }

        private static PerformanceHover F1(SharedClassConfusionMatrix counts, string target, bool spam = false)
        {
            return new(MetricId.F1, "F1 score", InterfaceTheme.F1, MetricResultNotes.F1(counts, spam),
                new("Harmonic mean", $"{counts.F1:P2}"),
                new("Target", target),
                new("Precision", MetricRow.FormatRate(counts.PositivePrecision)),
                new("Recall", MetricRow.FormatRate(counts.PositiveRecall)));
        }

        /// <summary>
        /// calculates F1 for the second text label or macro F1 for more than two classes
        /// </summary>
        internal static PerformanceHover[] Textual(ModelTrainingResult.Textual result)
        {
            var metrics = result.Metrics;
            var matrix = metrics.ConfusionMatrix.Counts;
            var sizes = matrix.Select(row => (int)row.Sum()).ToArray();
            int total = sizes.Sum();
            var rates = matrix.Select((row, i) => sizes[i] == 0 ? 0 : row[i] / sizes[i]).ToArray();
            bool sms = result.IsSms;
            int correct = (int)matrix.Select((row, i) => row[i]).Sum();
            var recalls = new List<PerformanceHoverRow> { new("Mean recall", $"{metrics.MacroAccuracy:P2}") };
            PerformanceHover f1;

            if (result.IsTwoClass)
            {
                var counts = result.TestCounts;
                recalls.Add(new($"{result.FirstLabel} recall", MetricRow.FormatRate(counts.NegativeRecall)));
                recalls.Add(new($"{result.SecondLabel} recall", MetricRow.FormatRate(counts.PositiveRecall)));
                f1 = F1(counts, result.SecondLabel, sms);
            }
            else
            {
                recalls.Add(new("Classes", $"{matrix.Count:N0}"));
                var scores = matrix.Select((row, i) => F1ScoreCalculator.FromCounts(
                    row[i], matrix.Sum(r => r[i]), sizes[i])).ToArray();
                f1 = new(MetricId.MacroF1, "Macro F1", InterfaceTheme.F1,
                    MetricResultNotes.MacroF1(result.F1, scores.Min(), scores.Max()),
                    new("Mean F1", $"{result.F1:P2}"), new("Classes", $"{matrix.Count:N0}"));
            }

            return WithIntervals(
            [
                new(MetricId.MacroAccuracy, "Macro accuracy", InterfaceTheme.Accuracy,
                    MetricResultNotes.TextualRecall(rates, result),
                    [.. recalls]),
                new(MetricId.MicroAccuracy, "Micro accuracy", InterfaceTheme.Accuracy,
                    MetricResultNotes.TextualAccuracy(result, correct, total, sizes),
                    new("Overall accuracy", $"{metrics.MicroAccuracy:P2}"),
                    new("Correct / tested", Ratio(correct, total)),
                    new("Incorrect predictions", $"{total - correct:N0}")),
                new(MetricId.LogLoss, "Log loss", InterfaceTheme.Loss,
                    MetricResultNotes.LogLoss(result.LogLoss, total - correct, result.ErrorLossShare),
                    new("Average loss", $"{result.LogLoss:F4}"),
                    new("Test messages", $"{total:N0}"),
                    new("Best possible loss", $"{0d:F4}")),
                f1
            ], result.Intervals);
        }

        /// <summary>
        /// adds the confidence interval without exceeding four rows
        /// </summary>
        private static PerformanceHover[] WithIntervals(PerformanceHover[] cards, TestMetricIntervals? intervals)
        {
            if (intervals == null)
                return cards;

            for (int i = 0; i < cards.Length; i++)
            {
                var card = cards[i];
                var rows = card.Rows;
                if (card.Id == MetricId.F1 && rows.Length == 4)
                {
                    // combine the target and F1 score to leave room for the interval
                    rows = [new($"{rows[1].Value} F1", rows[0].Value), rows[2], rows[3]];
                }

                cards[i] = card with { Rows = [.. rows, new("95% CI", IntervalText(intervals.Bounds[i]))] };
            }
            return cards;
        }

        private static string IntervalText(TestMetricIntervals.Range? bounds) =>
            bounds == null ? "Unavailable" : bounds.IsLoss
                ? $"{bounds.Lower:F4}-{bounds.Upper:F4}"
                : $"{bounds.Lower:P2}-{bounds.Upper:P2}";

        internal static PerformanceHover ConfidenceIntervals(ModelTrainingResult result, PerformanceHover[] cards)
        {
            string note = result.Intervals == null || result.Intervals.Bounds.All(b => b == null)
                ? "The test data did not support interval estimates for these metrics."
                : result is ModelTrainingResult.Binary
                    ? "The intervals use the test counts. Wider intervals indicate less precise estimates for this fitted model."
                    : result.IsSms
                        ? "Similar messages were resampled together. The intervals reflect uncertainty from the test set with the filter fixed."
                        : "The intervals reflect variation across resampled test messages. The trained model stayed fixed.";

            return new(MetricId.ConfidenceInterval, "95% confidence intervals", InterfaceTheme.Reference, note,
                [.. cards.Select((card, i) => new PerformanceHoverRow(card.Title, IntervalText(result.Intervals?.Bounds[i])))]);
        }

        /// <summary>
        /// compares the reference threshold with the one selected during validation
        /// </summary>
        internal static PerformanceHover[] Validation(SharedClassValidationSummary summary, ModelTrainingResult result)
        {
            string deviation = PerformanceDescription.FormatPercentagePoints(summary.StandardDeviation * 100);
            string reference = $"{summary.ReferenceThreshold:0.0}";
            string threshold = PerformanceDescription.FormatCutoff(summary.Threshold);
            string unit = summary.ReferenceThreshold == 0 ? "Raw score" : "Probability";
            string selection = MetricResultNotes.Threshold(summary, result.TestCounts);
            PerformanceHoverRow[] thresholdRows = summary.Comparison is { } comparison
                ? [new(unit, threshold), new("Pooled reference F1", $"{comparison.ReferenceF1:P2}"),
                    new("Pooled tuned F1", $"{comparison.TunedF1:P2}")]
                : [new(unit, threshold), new("Reference threshold", reference),
                    new("Validation records", $"{summary.Rows:N0}")];

            return
            [
                new(MetricId.MeanF1, "Mean F1", InterfaceTheme.F1,
                    MetricResultNotes.MeanF1(summary, result.F1),
                    new("Average F1", $"{summary.Mean:P2}"),
                    new("Lowest fold F1", $"{summary.FoldF1.Min():P2}"),
                    new("Highest fold F1", $"{summary.FoldF1.Max():P2}")),
                new(MetricId.F1Deviation, "F1 std. dev.", InterfaceTheme.Reference,
                    MetricResultNotes.Spread(summary),
                    new("Standard deviation", deviation),
                    new("Mean F1", $"{summary.Mean:P2}"),
                    new("Validation records", $"{summary.Rows:N0}")),
                new(MetricId.ReferenceThreshold, "Reference threshold", InterfaceTheme.Reference,
                    MetricResultNotes.Reference(summary),
                    new(unit, reference),
                    new("Folds", $"{summary.FoldF1.Count:N0}")),
                new(MetricId.SelectedThreshold, "Selected threshold", InterfaceTheme.Cutoff, selection, thresholdRows)
            ];
        }

        internal static PerformanceHover FoldSummary(SharedClassValidationSummary summary)
        {
            double low = summary.FoldF1.Min();
            double high = summary.FoldF1.Max();
            string range = low.ToString("P2") == high.ToString("P2")
                ? $"All folds scored {low:P2} after rounding. The choice of validation group had little effect on F1."
                : $"F1 ranged from {low:P2} to {high:P2}. The mean of {summary.Mean:P2} reflects all folds, including the lowest score.";
            return new(MetricId.Fold, ResultView.Folds, InterfaceTheme.Red, range,
                new("Mean F1", $"{summary.Mean:P2}"),
                new("Lowest fold F1", $"{low:P2}"),
                new("Highest fold F1", $"{high:P2}"),
                new("F1 std. dev.", PerformanceDescription.FormatPercentagePoints(summary.StandardDeviation * 100)));
        }

        internal static PerformanceHover[] Folds(SharedClassValidationSummary summary) =>
            summary.FoldF1.Select((value, i) => new PerformanceHover(
                MetricId.Fold, $"Fold {i + 1} F1", InterfaceTheme.F1,
                MetricResultNotes.Fold(i, summary),
                new("Fold F1", $"{value:P2}"),
                new("Mean F1", $"{summary.Mean:P2}"),
                new("Difference from mean", PerformanceDescription.FormatPercentagePoints((value - summary.Mean) * 100, signed: true)),
                new("Reference threshold", $"{summary.ReferenceThreshold:0.0}"))).ToArray();
    }
}
