using ML.Evaluation;
using ML.Models;
using ML.Visualization;
using static ML.WinForms.Presentation.HoverCards.MetricResultNotes;

namespace ML.WinForms.Presentation.HoverCards
{
    /// <summary>
    /// pairs a measure with its formatted value
    /// </summary>
    internal sealed record PerformanceHoverRow(string Label, string Value)
    {
        internal string? CompactLabel { get; init; }
    }

    /// <summary>
    /// stores the explanation shared by a chart result and its table cells
    /// </summary>
    internal sealed record PerformanceHover(
        MetricId Id, string Title, Color Swatch, string Explanation, params PerformanceHoverRow[] Rows)
    {
        internal string PlainText => string.Join(Environment.NewLine,
            Rows.Select(row => $"{row.Label}  {row.Value}").Prepend(Title).Append(Explanation));

        /// <summary>
        /// calculates precision or recall from the confusion matrix counts
        /// </summary>
        internal static PerformanceHover ClassMetric(
            int index, MetricRow worked, Color color, SharedClassConfusionMatrix counts)
        {
            // match the table order of PPV, TPR, NPV and TNR
            var (id, correct, total, rate, measure, ratio) = index switch
            {
                0 => (MetricId.Ppv, counts.TruePositives, counts.PredictedPositives, counts.PositivePrecision, "Precision", "Correct / predicted"),
                1 => (MetricId.Tpr, counts.TruePositives, counts.ActualPositives, counts.PositiveRecall, "Recall", "Found / actual"),
                2 => (MetricId.Npv, counts.TrueNegatives, counts.PredictedNegatives, counts.NegativePrecision, "Precision", "Correct / predicted"),
                3 => (MetricId.Tnr, counts.TrueNegatives, counts.ActualNegatives, counts.NegativeRecall, "Recall", "Found / actual"),
                _ => throw new ArgumentOutOfRangeException(nameof(index))
            };
            if (rate == null)
                return new(id, worked.Label, color, worked.Explanation, new PerformanceHoverRow(measure, "Undefined"));

            string summary = ClassRate(counts, index);
            string hits = index < 2 ? "True positives (TP)" : "True negatives (TN)";
            string errors = index is 0 or 3 ? "False positives (FP)" : "False negatives (FN)";
            return new(id, worked.Label, color, summary,
                new(measure, $"{rate:P2}"), new(ratio, $"{correct:N0} / {total:N0}"),
                new(hits, $"{correct:N0}"), new(errors, $"{total - correct:N0}"));
        }

        /// <summary>
        /// identifies one cell and its percentage within the actual class
        /// </summary>
        internal static PerformanceHover Confusion(
            int index, MetricRow cell, Color color, ModelTrainingResult result, SharedClassConfusionMatrix counts)
        {
            var (id, count) = index switch
            {
                0 => (MetricId.TrueNegative, counts.TrueNegatives),
                1 => (MetricId.FalsePositive, counts.FalsePositives),
                2 => (MetricId.FalseNegative, counts.FalseNegatives),
                3 => (MetricId.TruePositive, counts.TruePositives),
                _ => throw new ArgumentOutOfRangeException(nameof(index))
            };
            int total = index < 2 ? counts.ActualNegatives : counts.ActualPositives;
            string note = total == 0 ? "This class was absent from the test set. Its detection rate cannot be assessed."
                : result.IsSms ? TextualSmsCell(index, counts)
                : result is ModelTrainingResult.Binary ? BinaryCell(index, counts)
                : TextualCell(index, count, total, counts);
            return new(id, cell.Label, color, note,
                new("Count / row total", $"{count:N0} / {total:N0}"),
                new("Share of row", total == 0 ? "-" : $"{(double)count / total:P2}"),
                new("Actual class", index < 2 ? result.FirstLabel : result.SecondLabel),
                new("Predicted class", index % 2 == 0 ? result.FirstLabel : result.SecondLabel));
        }

        private static string BinaryCell(int index, SharedClassConfusionMatrix c) => index switch
        {
            0 when c.TrueNegatives == 0 => "The model flagged every negative case. Specificity was zero at this threshold.",
            0 => $"The model correctly identified {c.TrueNegatives:N0} of {Number(c.ActualNegatives, "negative case")}. " +
                (c.FalseNegatives == 0 ? "Every negative prediction was correct."
                                      : $"Its negative predictions also included {Number(c.FalseNegatives, "missed positive")}."),
            1 when c.FalsePositives == 0 => c.TruePositives == 0
                ? "The model raised no alerts. With no alerts to check, precision cannot be estimated."
                : "No negative cases triggered alerts. Every positive prediction was correct on this test.",
            1 => $"The model flagged {c.FalsePositives:N0} of {Number(c.ActualNegatives, "negative case")}. " +
                (c.TruePositives == 0 ? "Every alert was a false alarm."
                                      : $"These false alarms reduced the share of correct alerts to {c.PositivePrecision:P2}."),
            2 when c.FalseNegatives == 0 => "The model missed no positives. Reviewing the alerts would cover every positive case in this test.",
            2 => $"The model missed {c.FalseNegatives:N0} of {Number(c.ActualPositives, "positive case")}. This reduced recall to {c.PositiveRecall:P2}.",
            _ when c.TruePositives == 0 => "The model found no positives. Reviewing the alerts alone would miss every positive case.",
            _ => $"The model detected {c.TruePositives:N0} of {Number(c.ActualPositives, "positive case")}. " +
                (c.FalsePositives == 0 ? "It achieved this without raising a false alarm."
                                      : $"A review of all alerts would also include {Number(c.FalsePositives, "false alarm")}.")
        };

        private static string TextualCell(int index, int count, int total, SharedClassConfusionMatrix c)
        {
            if (index is 0 or 3)
            {
                int incoming = index == 0 ? c.FalseNegatives : c.FalsePositives;
                return $"The model recognized {count:N0} of {total:N0} messages in this class. " +
                    (incoming > 0 ? $"It also gave this label to {Number(incoming, "other message")} in error."
                                  : count > 0 ? "Every use of this label was correct."
                                              : "It never predicted this label.");
            }
            if (count == 0)
                return "The model made no errors in this direction. This class contributed no false alarms for the other label.";
            return $"The model assigned the wrong label to {count:N0} of {total:N0} messages in this class. " +
                $"These mistakes account for {(double)count / c.Incorrect:P1} of all errors.";
        }

        private static string TextualSmsCell(int index, SharedClassConfusionMatrix c) => index switch
        {
            0 => TextualSmsClassMetric(MetricId.Tnr, c),
            1 when c.FalsePositives == 0 => "No genuine messages triggered spam alerts. All genuine messages would reach the inbox.",
            1 when c.ActualNegatives == 1 => TextualSmsClassMetric(MetricId.Tnr, c),
            1 => $"The filter flagged {c.FalsePositives:N0} of {c.ActualNegatives:N0} genuine messages as spam. This reduced ham recall to {c.NegativeRecall:P2}.",
            2 when c.ActualPositives == 1 || c.FalseNegatives == 0 => TextualSmsClassMetric(MetricId.Tpr, c),
            2 => $"The filter missed {c.FalseNegatives:N0} of {c.ActualPositives:N0} spam messages. " +
                (c.FalseNegatives == 1 ? "This message would reach the inbox." : "These messages would reach the inbox."),
            _ when c.ActualPositives == 1 => TextualSmsClassMetric(MetricId.Tpr, c),
            _ when c.TruePositives == 0 => "The filter caught no spam. Every spam message in the test set would reach the inbox.",
            _ => $"The filter caught {c.TruePositives:N0} of {c.ActualPositives:N0} spam messages. " +
                (c.FalsePositives == 0 ? "No genuine messages would go to the spam folder."
                                      : $"The spam folder would also contain {Number(c.FalsePositives, "genuine message")}.")
        };

        /// <summary>
        /// appends the ranking or decision cutoff when available
        /// </summary>
        internal PerformanceHover WithCutoff(string label, double? cutoff, string? compactLabel = null)
        {
            if (cutoff == null)
                return this;

            var row = new PerformanceHoverRow(label, PerformanceDescription.FormatCutoff(cutoff.Value))
            {
                CompactLabel = compactLabel
            };
            return this with { Rows = [.. Rows, row] };
        }

        internal static PerformanceHover RocPoint(Color color, double fpr, double tpr, SharedClassConfusionMatrix current)
        {
            int hits = (int)Math.Round(tpr * current.ActualPositives);
            int alarms = (int)Math.Round(fpr * current.ActualNegatives);
            return new(MetricId.RocCurve, "ROC curve", color, AtCutoff(hits, alarms, current, false),
                new("True positive rate", $"{tpr:P2}"), new("False positive rate", $"{fpr:P2}"));
        }

        // Compare decisions on the same test records, without changing the model.
        private static string AtCutoff(int hits, int alarms, SharedClassConfusionMatrix current, bool spam)
        {
            int found = hits - current.TruePositives, extra = alarms - current.FalsePositives;
            if (hits == 0 && alarms == 0)
                return "This cutoff produces no alerts. Every positive case would be missed.";
            if (hits == current.ActualPositives && alarms == current.ActualNegatives)
                return spam ? "Every message would go to spam. No genuine message would reach the inbox."
                            : "Every record triggers an alert. Both recall and the false positive rate reach 100%.";
            if (found == 0 && extra == 0)
                return spam ? TextualSmsCell(3, current) : BinaryCell(3, current);

            string target = spam ? "spam message" : "positive case";
            string result = $"This cutoff finds {hits:N0} of {Number(current.ActualPositives, target)}. ";
            string change = found == 0 ? "as many detections"
                : Number(Math.Abs(found), found > 0 ? "more detection" : "fewer detection");
            string cost = extra == 0 ? "as many false alarms"
                : Number(Math.Abs(extra), extra > 0 ? "more false alarm" : "fewer false alarm");
            return result + $"Compared with the final decisions, it yields {change} and {cost}.";
        }

        internal static PerformanceHover PrecisionRecallPoint(Color color, ModelTrainingResult result, SharedClassPrecisionRecallPoint point, SharedClassConfusionMatrix current) =>
            new(MetricId.PrecisionRecall, result is ModelTrainingResult.Binary ? "Precision and recall" : $"Precision and recall for {result.Target}", color,
                AtCutoff(point.Hits, point.Predictions - point.Hits, current, result.IsSms),
                new("Precision", $"{point.Precision:P2}"),
                new("Recall", $"{point.Recall:P2}"),
                new("Correct / predicted", $"{point.Hits:N0} / {point.Predictions:N0}"),
                new("Found / actual", $"{point.Hits:N0} / {point.Positives:N0}"));

        internal static PerformanceHover ModelResult(Color color, ModelTrainingResult result, SharedClassPrecisionRecallPoint point, SharedClassConfusionMatrix current) =>
            new(MetricId.ModelResult, result is ModelTrainingResult.Binary ? "Model result" : $"Model result for {result.Target}", color,
                AtCutoff(point.Hits, point.Predictions - point.Hits, current, result.IsSms),
                new("F1 score", $"{point.F1:P2}"),
                new("Precision", $"{point.Precision:P2}"),
                new("Recall", $"{point.Recall:P2}"));

        internal static PerformanceHover TextualSmsGain(Color color, string target, TextualSmsGainPoint point, bool isSpam)
        {
            string kind = isSpam ? "spam" : "genuine";
            string order = isSpam ? "highest" : "lowest";
            string note = point.Inspected == point.Total
                ? "All messages have been reviewed. Any ranking finds the entire class at this point."
                : point.Inspected == 0
                    ? "No messages have been reviewed. Lift is undefined until the first review."
                    : $"Reviewing {Number(point.Inspected, "message")} with the {order} spam scores found {Number(point.Found, kind + " message")}. " +
                      $"Random selection would find {point.Expected:N2} on average.";
            return new(MetricId.Gains, $"{target} cumulative gains", color, note,
                new("Messages inspected", $"{point.Population:P2}"), new($"{target} captured", $"{point.Gain:P2}"),
                new($"{target} found", $"{point.Found:N0} / {point.ClassSize:N0}"),
                new("Lift", point.Lift.HasValue ? $"{point.Lift:F2}×" : "-"));
        }

        internal static PerformanceHover TextualSmsReview(int index, MetricRow metric, TextualSmsGainPoint review)
        {
            var (id, color) = index switch
            {
                0 => (MetricId.Inspected, ChartPalette.Ham),
                1 => (MetricId.SpamCaptured, ChartPalette.Spam),
                2 => (MetricId.SpamFound, ChartPalette.Spam),
                3 => (MetricId.Lift, ChartPalette.PositivePrecision),
                _ => throw new ArgumentOutOfRangeException(nameof(index))
            };
            var detail = index switch
            {
                0 => new PerformanceHoverRow("Inspected / total", $"{review.Inspected:N0} / {review.Total:N0}"),
                1 => new PerformanceHoverRow("Spam found", $"{review.Found:N0} / {review.ClassSize:N0}"),
                2 => new PerformanceHoverRow("Spam outside review", $"{review.ClassSize - review.Found:N0}"),
                _ => new PerformanceHoverRow("Expected at random", $"{review.Expected:N2}")
            };
            return new(id, metric.Label, color, metric.Explanation,
                new(metric.Label, metric.Value), detail,
                index == 0 ? new("Spam captured", $"{review.Gain:P2}") : new("Messages inspected", $"{review.Population:P2}"));
        }

        internal static PerformanceHover RandomSelection(Color color, TextualSmsGainPoint review) =>
            new(MetricId.Gains, "Random selection", color,
                $"At the highlighted review size, random selection would find {review.Expected:N2} spam messages on average. " +
                $"The top {Number(review.Inspected, "message")} contained {review.Found:N0}.",
                new("Messages inspected", $"{review.Population:P2}"),
                new("Expected spam capture", $"{review.Population:P2}"),
                new("Actual spam capture", $"{review.Gain:P2}"));

        internal static PerformanceHover RandomRanking(Color color, SharedClassConfusionMatrix c)
        {
            string note = c.PredictedPositives == 0 || c.Total == 0
                ? "The model raised no alerts. Random selection of the same size would also find no cases."
                : $"The model detected {Number(c.TruePositives, "positive case")} in {Number(c.PredictedPositives, "alert")}. " +
                  $"A random selection of that size would find {(double)c.ActualPositives * c.PredictedPositives / c.Total:N1} on average.";
            return new(MetricId.RocCurve, "Random ranking", color, note,
                new PerformanceHoverRow("Expected AUC", SharedClassRocChart.FormatAuc(0.5)));
        }

        /// <summary>
        /// uses column totals for precision and row totals for recall
        /// </summary>
        internal static PerformanceHover TextualSmsMetric(
            int index, MetricRow metric, SharedClassConfusionMatrix counts)
        {
            var (id, color, correct, total, ratio) = index switch
            {
                0 => (MetricId.Npv, ChartPalette.Ham, counts.TrueNegatives, counts.PredictedNegatives, "Genuine / accepted"),
                1 => (MetricId.Tnr, ChartPalette.HamRecall, counts.TrueNegatives, counts.ActualNegatives, "Accepted / all ham"),
                2 => (MetricId.Ppv, ChartPalette.Spam, counts.TruePositives, counts.PredictedPositives, "Spam / flagged"),
                3 => (MetricId.Tpr, ChartPalette.SpamRecall, counts.TruePositives, counts.ActualPositives, "Caught / all spam"),
                _ => throw new ArgumentOutOfRangeException(nameof(index))
            };
            string measure = id is MetricId.Npv or MetricId.Ppv ? "Precision" : "Recall";
            if (total == 0)
                return new(id, metric.Label, color, metric.Explanation, new PerformanceHoverRow(measure, "Undefined"));

            string hits = id is MetricId.Npv or MetricId.Tnr ? "Ham accepted (TN)" : "Spam caught (TP)";
            string errors = id is MetricId.Npv or MetricId.Tpr ? "Missed spam (FN)" : "False alarms (FP)";
            return new(id, metric.Label, color, TextualSmsClassMetric(id, counts),
                new(measure, metric.Value), new(ratio, $"{correct:N0} / {total:N0}"),
                new(hits, $"{correct:N0}"), new(errors, $"{total - correct:N0}"));
        }
    }
}
