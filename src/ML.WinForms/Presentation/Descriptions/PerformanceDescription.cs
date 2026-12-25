using ML.Evaluation;
using ML.Visualization;
using ML.Models;

namespace ML.WinForms.Presentation
{
    /// <summary>
    /// formats the counts and rates shown with each evaluation chart
    /// </summary>
    internal static class PerformanceDescription
    {
        // chart is offered only when the current test result can supply its data
        internal static IEnumerable<string> AvailableCharts(ModelTrainingResult result)
        {
            if (!result.IsTwoClass)
                yield break;

            if (result is ModelTrainingResult.Binary)
                yield return EvaluationChartNames.ClassMetrics;

            yield return EvaluationChartNames.ConfusionMatrix;

            if (result is ModelTrainingResult.Textual { SmsGains: not null })
                yield return EvaluationChartNames.CumulativeGains;
            else if (result is ModelTrainingResult.Binary or ModelTrainingResult.Textual { Roc: not null })
                yield return EvaluationChartNames.RocCurve;

            if (result.PrecisionRecall != null)
                yield return EvaluationChartNames.PrecisionRecallCurve;
        }

        private const string Ppv = "Positive precision (PPV)";
        private const string Tpr = "Positive recall (TPR)";
        private const string Npv = "Negative precision (NPV)";
        private const string Tnr = "Negative recall (TNR)";

        // each formula stays on its own line within the metric paragraph
        private const string PpvFormula = "PPV = TP / (TP + FP)";
        private const string TprFormula = "TPR = TP / (TP + FN)";
        private const string NpvFormula = "NPV = TN / (TN + FN)";
        private const string TnrFormula = "TNR = TN / (TN + FP)";

        /// <summary>
        /// explains how predicted and actual counts determine precision and recall
        /// </summary>
        public static Explanation GetBinaryClassMetricsDescription(SharedClassConfusionMatrix counts)
        {
            var (tp, fn, fp, tn) = counts;
            MetricRow[] calculations =
            [
                Calculation(Ppv, tp, fp, "positive predictions",
                    "The share of positive predictions that were correct."),
                Calculation(Tpr, tp, fn, "actual positive cases",
                    "The proportion of actual positives identified correctly, also called sensitivity."),
                Calculation(Npv, tn, fn, "negative predictions",
                    "The share of negative predictions that were correct."),
                Calculation(Tnr, tn, fp, "actual negative cases",
                    "The share of actual negatives identified correctly, also called specificity.")
            ];

            return Explanation.ForChart(
                [
                    new("Precision and recall", "count the same correct cases (TP or TN). Precision uses the predicted total for that class. Recall uses its actual total."),
                    new(Ppv, $"is the share of positive predictions that are correct.\n{PpvFormula}"),
                    new(Tpr, $"is the share of positive cases the model detects.\n{TprFormula}"),
                    new(Npv, $"is the share of negative predictions that are correct.\n{NpvFormula}"),
                    new(Tnr, $"is the share of negative cases the model correctly identifies.\n{TnrFormula}"),
                    new("False positives (FP)", "are negatives classified as positive. They lower PPV and TNR."),
                    new("False negatives (FN)", "are positives classified as negative. They lower NPV and TPR.")
                ]) with
            {
                WorkedMetrics = Array.AsReadOnly(calculations)
            };
        }

        private static MetricRow Calculation(string name, int correct, int errors, string group, string explanation)
        {
            int total = correct + errors;
            if (total == 0)
                return new(name, "Undefined", UndefinedRate(group));

            return new(name, $"{correct:N0} / {total:N0} = {(double)correct / total:P2}", explanation);
        }

        /// <summary>
        /// explains how to compare detection and false alarms across thresholds
        /// </summary>
        public static Explanation GetRocCurveDescription()
        {
            return Explanation.ForChart(
                [
                    new("ROC AUC", "measures how well the model ranks positives above negatives. Higher values indicate better separation."),
                    new("True positive rate (TPR)", "shows the share of positives detected at each threshold (vertical axis)."),
                    new("False positive rate (FPR)", "shows the share of negatives flagged as positive (horizontal axis)."),
                    new("The dashed line", "represents random ranking. Points near the upper left indicate high recall and a low false positive rate.")
                ]);
        }

        // SMS matrix uses spam as the positive class and ham as the negative class
        private const string HamPrecision = "Ham precision (NPV)";
        private const string HamRecall = "Ham recall (TNR)";
        private const string SpamPrecision = "Spam precision (PPV)";
        private const string SpamRecall = "Spam recall (TPR)";

        private static readonly ExplanationSection[] SmsClassMetrics =
        [
            new("Precision and recall", "use the same diagonal count for each class. Precision uses the column total and recall uses the row total."),
            new(HamPrecision, $"is the share of messages classified as ham that are genuine.\n{NpvFormula}"),
            new(HamRecall, $"is the share of genuine messages accepted as ham.\n{TnrFormula}"),
            new(SpamPrecision, $"is the share of flagged messages that are spam.\n{PpvFormula}"),
            new(SpamRecall, $"is the share of all spam messages the filter detects.\n{TprFormula}")
        ];

        /// <summary>
        /// use one target throughout. Each cell has one name, count and interpretation
        /// </summary>
        public static Explanation GetConfusionMatrixDescription(SharedClassConfusionMatrix counts, ModelTrainingResult result)
        {
            var (tp, fn, fp, tn) = counts;
            bool sms = result.IsSms;
            bool binary = result is ModelTrainingResult.Binary;
            string negative = binary ? "negative" : $"“{result.FirstLabel}”";
            string positive = binary ? "positive" : $"“{result.SecondLabel}”";
            string alarms = $"{fp:N0} of {counts.ActualNegatives:N0}";
            string misses = $"{fn:N0} of {counts.ActualPositives:N0}";

            MetricRow[] cells =
            [
                new(sms ? "Ham accepted (TN)" : "True negatives (TN)", $"{tn:N0}",
                    sms ? $"The filter correctly classified {tn:N0} of {counts.ActualNegatives:N0} genuine messages."
                        : $"The model correctly classified {tn:N0} of {counts.ActualNegatives:N0} {negative} cases."),
                new(sms ? "False alarms (FP)" : "False positives (FP)", $"{fp:N0}",
                    sms ? $"The filter flagged {alarms} genuine messages as spam."
                        : $"The model labeled {alarms} {negative} cases as {positive}."),
                new(sms ? "Missed spam (FN)" : "False negatives (FN)", $"{fn:N0}",
                    sms ? $"The filter classified {misses} spam messages as genuine."
                        : $"The model labeled {misses} {positive} cases as {negative}."),
                new(sms ? "Spam caught (TP)" : "True positives (TP)", $"{tp:N0}",
                    sms ? $"The filter correctly identified {tp:N0} of {counts.ActualPositives:N0} spam messages."
                        : $"The model correctly identified {tp:N0} of {counts.ActualPositives:N0} {positive} cases.")
            ];

            return Explanation.ForChart(
                [
                    new("Rows", "show actual classes."),
                    new("Columns", "show predictions."),
                    new("Diagonal cells", "show correct predictions. Accuracy is (TN\u00A0+\u00A0TP) divided by the total."),
                    new("True negatives (TN)", sms ? "are genuine messages accepted as ham."
                        : $"are correctly identified {negative} cases."),
                    new("False positives (FP)", sms ? "are genuine messages flagged as spam. They reduce ham recall and spam precision."
                        : $"are {negative} cases classified as {positive}."),
                    new("False negatives (FN)", sms ? "are spam messages accepted as ham. They reduce spam recall and ham precision."
                        : $"are {positive} cases classified as {negative}."),
                    new("True positives (TP)", sms ? "are correctly detected spam messages."
                        : $"are correctly identified {positive} cases."),
                    .. (sms ? SmsClassMetrics : [])
                ]) with { WorkedMetrics = Array.AsReadOnly(cells) };
        }

        /// <summary>
        /// relates the share of messages reviewed to the share of each class found
        /// </summary>
        public static Explanation GetTextualSmsGainsDescription()
        {
            return Explanation.ForChart(
                [
                    new("Cumulative gains", "show how quickly the ranking finds each class. The spam curve starts with the highest spam scores. The ham curve starts with the lowest."),
                    new("The highlighted point", "marks the top score groups covering up to 10% of messages. If the first tied group alone exceeds 10%, it is included in full."),
                    new("Messages inspected", "shows the share of test messages reviewed (horizontal axis)."),
                    new("Target class found", "shows the share of all spam or all ham found so far (vertical axis)."),
                    new("Spam found", "gives the count at the highlighted point. Spam captured expresses this count as a share of all test spam."),
                    new("The dashed line", "shows the expected share for a random review. Its card uses the review size at the highlighted point."),
                    new("Lift", "is the share of the class found divided by the share of messages inspected. A lift of 2× means twice as many matches as expected at random.")
                ]);
        }

        // observed cutoffs are float scores. Preserve the score on round-trip,
        // including when two adjacent scores would otherwise share a label.
        public static string FormatCutoff(double threshold) =>
            (float)threshold == threshold ? ((float)threshold).ToString("R") : threshold.ToString("R");

        // callers supply percentage points, including the sign for changes
        public static string FormatPercentagePoints(double points, bool signed = false) =>
            signed ? $"{points:+0.00;-0.00;0.00} pp" : $"{points:F2} pp";

        public static IReadOnlyList<MetricRow> GetRocCurveRows(double auc)
        {
            string meaning = auc switch
            {
                1 => "Every positive scored higher than every negative. A single cutoff could separate the test classes.",
                0 => "Every negative scored higher than every positive. The ranking reversed the two classes.",
                _ when SharedClassRocChart.FormatAuc(auc) == SharedClassRocChart.FormatAuc(0.5) => "The model ranked the two classes no better than chance at this precision.",
                _ => $"The model ranked the positive case higher in {auc:P2} of positive-negative pairs. Tied scores count as half a pair."
            };
            return [new("ROC AUC", SharedClassRocChart.FormatAuc(auc), $"ROC AUC was {SharedClassRocChart.FormatAuc(auc)}. {meaning}")];
        }

        public static IReadOnlyList<MetricRow> GetBinaryClassMetricsRows(SharedClassConfusionMatrix counts) =>
        [
            RateRow(Ppv, counts.PositivePrecision, "positive predictions",
                "Positive predictive value is the share of positive predictions that were correct."),
            RateRow(Tpr, counts.PositiveRecall, "actual positive cases",
                "The true positive rate is the share of actual positive cases the model identified correctly."),
            RateRow(Npv, counts.NegativePrecision, "negative predictions",
                "Negative predictive value is the share of negative predictions that were correct."),
            RateRow(Tnr, counts.NegativeRecall, "actual negative cases",
                "The true negative rate, also called specificity, is the share of actual negative cases the model identified correctly.")
        ];

        /// <summary>
        /// groups each class by prediction for precision and by actual label for recall
        /// </summary>
        public static IReadOnlyList<MetricRow> GetTextualSmsMatrixRows(SharedClassConfusionMatrix counts) =>
        [
            RateRow(HamPrecision, counts.NegativePrecision, "messages classified as ham",
                "The share of accepted messages that were genuine."),
            RateRow(HamRecall, counts.NegativeRecall, "genuine messages",
                "The share of genuine messages accepted as ham."),
            RateRow(SpamPrecision, counts.PositivePrecision, "messages flagged as spam",
                "The share of flagged messages that were spam."),
            RateRow(SpamRecall, counts.PositiveRecall, "spam messages",
                "The share of spam messages correctly flagged.")
        ];

        // the review budget is independent of the classifier's decision threshold
        public static IReadOnlyList<MetricRow> GetTextualSmsGainsRows(TextualSmsGainPoint review)
        {
            string spam = HoverCards.MetricResultNotes.Number(review.ClassSize, "spam message");
            string comparison = review.Lift switch
            {
                null => "Lift is undefined before the first inspection.",
                double lift when Math.Round(lift, 2) == 1 => "This matches random selection at the displayed precision.",
                > 1 => $"The ranking found {review.Lift:F2} times as much spam as expected.",
                _ => "The ranking found less spam than expected."
            };
            string budget = review.Population > 0.10
                ? "The top group alone exceeded 10%. All messages with that score were included."
                : $"These highest-ranked messages contained {review.Gain:P2} of all spam.";
            string capture = review.Found == review.ClassSize
                ? "The review included every spam message in the test set."
                : $"The review excluded {HoverCards.MetricResultNotes.Number(review.ClassSize - review.Found, "spam message")}.";
            string composition = review.Found == review.Inspected
                ? "Every message in the review was spam."
                : $"The review also included {HoverCards.MetricResultNotes.Number(review.Inspected - review.Found, "genuine message")}.";
            return
            [
                new("Messages inspected", $"{review.Population:P2}",
                    $"The review covers {review.Inspected:N0} of {review.Total:N0} test messages. {budget}"),
                new("Spam captured", $"{review.Gain:P2}",
                    $"Inspecting {review.Population:P2} of messages found {review.Gain:P2} of the spam. {capture}"),
                new("Spam found", $"{review.Found:N0} / {review.ClassSize:N0}",
                    $"The review found {review.Found:N0} of {spam}. {composition}"),
                new("Lift", review.Lift.HasValue ? $"{review.Lift:F2}×" : "-",
                    $"The review found {HoverCards.MetricResultNotes.Number(review.Found, "spam message")}. Random selection would average {review.Expected:N2}. {comparison}")
            ];
        }

        private static MetricRow RateRow(string name, double? rate, string group, string explanation) =>
            rate.HasValue ? new(name, $"{rate:P2}", explanation) : new(name, "-", UndefinedRate(group));

        private static string UndefinedRate(string group) =>
            $"There are no {group} in this test set. The model's performance on this measure cannot be estimated.";

        public static Explanation GetPrecisionRecallDescription(ModelTrainingResult result, bool hasPrediction)
        {
            bool binary = result is ModelTrainingResult.Binary;
            string label = binary ? "positive" : result.IsSms ? "spam" : $"“{result.Target}”";
            string cases = binary ? "positive cases" : $"{label} messages";
            return Explanation.ForChart(
                [
                    new("Average precision (AP)", "is the mean precision across cutoffs, weighted by the increase in recall. Higher AP indicates better ranking of the target class."),
                    new("Baseline precision", $"is the share of {cases} in the test set. The dashed line marks this level."),
                    new("Precision", $"measures how often a {label} prediction is correct. False positives lower precision."),
                    new("Recall", $"measures the share of actual {cases} detected. False negatives lower recall."),
                    hasPrediction
                        ? new("The highlighted point", "shows precision and recall for the final decisions. Other points use ranking scores, which may differ from the decision threshold.")
                        : new("The model point", "is absent when the model makes no target predictions. Precision is undefined in that case.")
                ]);
        }

        public static IReadOnlyList<MetricRow> GetPrecisionRecallRows(SharedClassPrecisionRecallData data, ModelTrainingResult result)
        {
            // use one complete score group as an example of how far down the ranking to look
            var half = data.Points.First(p => p.Hits >= data.Positives / 2.0);
            bool binary = result is ModelTrainingResult.Binary;
            string cases = binary ? "positive cases" : result.IsSms ? "spam messages" : "target messages";
            string items = binary ? "records" : "messages";
            string comparison = $"Average precision was {data.AveragePrecision:P2}. " +
                $"The top {half.Predictions:N0} of {data.Total:N0} {items} included {half.Hits:N0} of {data.Positives:N0} {cases}.";
            double expected = half.Predictions * data.Baseline;
            string reference = $"{data.Positives:N0} of {data.Total:N0} {items} were {cases}. " +
                $"A random review of {half.Predictions:N0} would find {expected:N1} on average. Ranking by score found {half.Hits:N0}.";
            return
            [
                new("Average precision (AP)", $"{data.AveragePrecision:P2}", comparison),
                new("Baseline precision", $"{data.Baseline:P2}", reference)
            ];
        }
    }
}
