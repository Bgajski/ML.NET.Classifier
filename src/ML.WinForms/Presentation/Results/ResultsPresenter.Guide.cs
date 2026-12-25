using ML.Evaluation;
using ML.Models;
using ML.WinForms.Presentation.HoverCards;

namespace ML.WinForms.Presentation
{
    internal sealed partial class ResultsPresenter
    {
        /// <summary>
        /// summarizes the current results when the pointer rests on the red heading
        /// </summary>
        private static PerformanceHover SummarizeResults(
            ResultView view, ModelTrainingResult result, IReadOnlyList<MetricRow> rows, PerformanceHover[] cards)
        {
            if (view.Id == MetricId.Fold && result.Validation is { } folds)
                return ModelMetricHover.FoldSummary(folds);

            if (view.Id == MetricId.Importance)
                return cards[0] with { Id = view.Id, Title = $"Top feature ({rows[0].Label})" };

            string summary = view.Id switch
            {
                MetricId.Validation when result.Validation is { } validation => MetricResultNotes.Validation(validation),
                MetricId.Calibration when result.Validation?.Calibration is { } report =>
                    CalibrationDirection(report, result),
                MetricId.Metrics when !result.IsTwoClass => cards[1].Explanation,
                MetricId.Metrics => ErrorSummary(result.TestCounts, result.IsSms),
                _ => cards[0].Explanation
            };
            int count = view.Id == MetricId.Calibration ? 2 : 4;
            return new PerformanceHover(view.Id, view.Title, InterfaceTheme.Red, summary,
                [.. rows.Take(count).Select(row => new PerformanceHoverRow(row.Label, row.Value))]);
        }

        private static string ErrorSummary(SharedClassConfusionMatrix c, bool sms)
        {
            int misses = c.FalseNegatives, alarms = c.FalsePositives;
            if (misses + alarms == 0)
                return "The model made no errors on the test set. This sample gives no examples of where it can fail.";
            if (sms)
            {
                if (alarms == 0)
                    return $"The filter missed {MetricResultNotes.Number(misses, "spam message")}. Every error would let spam reach the inbox.";
                if (misses == 0)
                    return $"The filter flagged {MetricResultNotes.Number(alarms, "genuine message")}. Every error would send a genuine message to spam.";
                string report = $"The filter missed {MetricResultNotes.Number(misses, "spam message")} and flagged {MetricResultNotes.Number(alarms, "genuine message")}.";
                if (misses == alarms)
                    return report + " Misses and false alarms contributed equally to the error rate.";
                return report + (misses > alarms ? " Most errors would let spam reach the inbox."
                                                 : " Most errors would send genuine messages to spam.");
            }
            string result = $"The model missed {MetricResultNotes.Number(misses, "positive")} and raised {MetricResultNotes.Number(alarms, "false alarm")}.";
            if (misses == alarms)
                return result + " The alert count matched the positive count despite these errors.";
            return result + (alarms > misses ? " It flagged more records than were actually positive."
                                             : " It flagged fewer records than were actually positive.");
        }

        private static string CalibrationDirection(SharedClassCalibrationMetrics report, ModelTrainingResult result)
        {
            double gap = report.MeanProbability - report.ObservedRate;
            string cases = result.IsSms ? "spam messages" : result is ModelTrainingResult.Binary ? "positives" : "target messages";
            if (Math.Abs(gap) * report.Count < 0.5)
                return $"The estimated total matched the {report.Count * report.ObservedRate:N0} observed {cases} after rounding. Individual groups can still differ.";
            string bias = gap > 0 ? "too high" : "too low";
            return $"The model expected about {report.Count * report.MeanProbability:N0} {cases} in validation and the data contained {report.Count * report.ObservedRate:N0}. " +
                $"Its probabilities were {bias} on average.";
        }

        private static PerformanceHover ImportanceExample(MetricId id, IReadOnlyList<FeatureImportance> features,
            PerformanceHover[] cards, PerformanceHover summary)
        {
            var indices = Enumerable.Range(0, features.Count);
            if (id == MetricId.NegativeDecrease)
            {
                int index = indices.MinBy(i => features[i].Decrease);
                if (Math.Round(features[index].Decrease * 100, 2, MidpointRounding.AwayFromZero) < 0)
                    return cards[index];
                return new PerformanceHover(id, "Negative F1 decrease", InterfaceTheme.Reference,
                    "Mean F1 never rose after shuffling a feature. This test found no evidence that any single feature reduced F1.",
                    new PerformanceHoverRow("Features tested", $"{cards.Length:N0}"));
            }
            if (id == MetricId.ShuffleDeviation)
            {
                int index = indices.MaxBy(i => features[i].Deviation);
                var feature = features[index];
                string explanation = feature.Deviation < 0.00005
                    ? "The model performed about the same across repeats. Changing the shuffle made little difference."
                    : feature.F1Drops > 0 && feature.F1Gains > 0
                        ? "This feature gave the widest variation. Some shuffles improved F1 and others reduced it, so the direction is uncertain."
                        : "This feature gave the widest variation. The estimated size of its effect depends on how its values were shuffled.";
                return cards[index] with { Explanation = explanation };
            }
            if (id == MetricId.F1Decrease && features[0].LogLossIncrease.HasValue)
            {
                int index = indices.MaxBy(i => Math.Abs(features[i].Decrease));
                string effect = Math.Abs(features[index].Decrease) < 0.00005
                    ? "Mean F1 was unchanged after shuffling each pattern. No single pattern clearly improved F1 on this test."
                    : cards[index].Explanation;
                return cards[index] with { Explanation = effect };
            }
            if (id != MetricId.Importance)
                return cards[0];

            var top = features[0];
            string note = top.LogLossIncrease is { } loss
                ? loss >= 0.000005
                    ? "Among the tested patterns, shuffling this one raised log loss the most. Its values helped estimate class probabilities."
                    : "None of the tested patterns increased mean log loss at this precision. The test showed no clear benefit for any one pattern."
                : top.Decrease >= 0.00005
                    ? "Shuffling this feature caused the largest average drop in F1. The model relied on it to distinguish the two classes."
                    : "No feature showed a mean F1 drop at this precision. This test found no clear benefit from any single feature.";
            return summary with { Explanation = note };
        }

        private sealed record GuideLine(MetricId Id, string Title, string Text);

        // Guide paragraphs depend on the classification task. Only hover cards interpret scores.
        private static GuideLine[] DescribeResults(MetricId view, ModelTrainingResult result)
        {
            bool numeric = result is ModelTrainingResult.Binary;
            bool multiclass = !result.IsTwoClass;
            bool sms = result.IsSms;
            string item = numeric ? "record" : "message";
            string items = item + "s";
            string target = numeric ? "positive cases" : sms ? "spam" : $"“{result.Target}” messages";
            var intervals = new GuideLine(MetricId.ConfidenceInterval, "95% confidence intervals (CI)",
                "reflect uncertainty from the test sample with the model and decision rule fixed. They exclude variation from retraining.");

            return view switch
            {
                MetricId.Validation =>
                [
                    new(MetricId.MeanF1, "Mean F1",
                        "averages F1 across the five folds at the reference threshold. Each fold has equal weight."),
                    new(MetricId.F1Deviation, "F1 std. dev.",
                        "measures how much F1 varies across folds. A smaller value indicates more consistent performance."),
                    new(MetricId.ReferenceThreshold, "Reference threshold",
                        "is the fixed cutoff used to compare F1 scores across folds."),
                    new(MetricId.SelectedThreshold, "Selected threshold",
                        result.Validation?.MinimumPrecision is { } floor
                            ? $"maximizes validation F1 among thresholds with at least {floor:P0} spam precision. " +
                              "If none qualify, the reference threshold applies. Test precision may differ."
                            : result.Validation?.Comparison != null
                                ? "uses pooled validation F1. The reference threshold stays in place unless tuning improves F1 across the outer folds."
                                : "maximizes F1 across the combined validation predictions.")
                ],
                MetricId.Fold =>
                [
                    new(MetricId.Fold, "Each fold",
                        $"is one of five groups of {items}. Each group serves once as the validation set for a model trained on the other four. " +
                        $"This estimates performance on new {items}."),
                    new(MetricId.F1, "Fold F1",
                        $"summarizes precision and recall for {target} in the held-out group. Both misses and false alarms reduce F1."),
                    new(MetricId.F1Deviation, "Variation across folds",
                        "shows how sensitive F1 is to the choice of training and validation groups. A single split can hide this variation.")
                ],
                MetricId.Calibration =>
                [
                    new(MetricId.Brier, "Brier score",
                        sms ? "averages the squared errors of spam probabilities for all messages (ham = 0, spam = 1). Large errors count more. Lower scores are better."
                            : "is the mean squared error of the predicted probabilities against outcomes of 0 or 1. Squaring penalizes large errors more heavily."),
                    new(MetricId.Ece, "Mean gap (ECE)",
                        $"averages the absolute gaps between predicted and observed rates. Weighting by band size gives each {item} equal weight. Gaps are in percentage points (pp)."),
                    new(MetricId.Band, "Probability bands",
                        "include the lower bound. Only the last includes its upper bound. Gaps use unrounded rates. A positive gap indicates overestimation and a negative gap indicates underestimation.")
                ],
                MetricId.Importance when numeric =>
                [
                    new(MetricId.F1Decrease, "F1 decrease",
                        "is the original F1 minus the mean F1 after shuffling one feature. It estimates how much the fitted model relies on that feature."),
                    new(MetricId.Importance, "Shuffling",
                        "redistributes the values across test records while the model and cutoff remain fixed. A larger decrease indicates greater reliance."),
                    new(MetricId.NegativeDecrease, "A negative value",
                        "means F1 rose after shuffling. This alone does not establish that removing the feature would improve the model."),
                    new(MetricId.ShuffleDeviation, "Shuffle SD",
                        "measures variation across shuffles. Lower values indicate a more stable estimate.")
                ],
                MetricId.Importance =>
                [
                    new(MetricId.Importance, "Text patterns",
                        "include words, phrases and character sequences. In a sequence, “space” marks a blank, and “start” and “end” mark message boundaries." +
                        (sms ? " The percentages show how often the pattern occurs in each training class." : " Patterns are selected from the training messages.")),
                    new(MetricId.LogLossIncrease, "Δ log loss",
                        "is the mean log loss after shuffling a pattern across test messages minus the original loss. " +
                        (sms ? "A positive value means the pattern helped estimate probabilities. It may help identify ham or spam."
                             : "A positive value means the pattern helped estimate class probabilities.")),
                    new(MetricId.F1Decrease, multiclass ? "Macro F1 drop" : "F1 drop",
                        (multiclass ? "measures the decrease in mean per-class F1 after shuffling." : "measures the decrease in F1 after shuffling.") +
                        " A negative value means F1 rose. Probabilities can change without affecting F1.")
                ],
                MetricId.Metrics when numeric =>
                [
                    new(MetricId.Accuracy, "Accuracy",
                        "is the proportion of correct test predictions. The more frequent class contributes more to this measure."),
                    new(MetricId.Precision, "Precision",
                        "is the proportion of positive predictions that are correct. False positives reduce precision."),
                    new(MetricId.Recall, "Recall",
                        "is the proportion of actual positive cases correctly identified. False negatives reduce recall."),
                    new(MetricId.F1, "F1 score",
                        "is the harmonic mean of precision and recall. Both false alarms and missed positives lower the score."),
                    intervals
                ],
                MetricId.Metrics =>
                [
                    new(MetricId.MacroAccuracy, "Macro accuracy",
                        sms ? "is the mean recall for ham and spam. Each class receives equal weight."
                            : "is the mean recall across classes. Each class receives equal weight."),
                    new(MetricId.MicroAccuracy, "Micro accuracy",
                        "is the proportion of correctly classified messages. Each message has equal weight."),
                    new(MetricId.LogLoss, "Log loss",
                        "is the mean negative log probability of the true class. A low probability for the true class incurs a larger penalty."),
                    multiclass
                        ? new(MetricId.MacroF1, "Macro F1",
                            "is the mean of the individual class F1 scores. Each class has equal weight.")
                        : new(MetricId.F1, "F1 score", sms
                            ? "is the harmonic mean of spam precision and recall. It reflects missed spam and false alarms."
                            : $"is the harmonic mean of precision and recall for {target}."),
                    intervals
                ],
                _ => throw new ArgumentOutOfRangeException(nameof(view))
            };
        }
    }
}
