using ML.Evaluation;
using ML.Models;

namespace ML.WinForms.Presentation.HoverCards
{
    // Explain the current result only on hover. The guides are independent of the run.
    internal static class MetricResultNotes
    {
        internal static string Number(int n, string noun) => $"{n:N0} {noun}{(n == 1 ? "" : "s")}";

        internal static string BinaryAccuracy(SharedClassConfusionMatrix c)
        {
            int correct = c.Correct;
            int total = c.Total;
            if (total == 0)
                return "No records were tested. Overall accuracy cannot be estimated.";

            string result = $"The model classified {correct:N0} of {Number(total, "record")} correctly.";
            if (c.ActualPositives == 0 || c.ActualNegatives == 0)
                return result + " Only one class was present, so this test cannot assess both classes.";
            if (correct == 0)
                return result + " Every positive and negative case received the opposite label.";

            bool negative = c.ActualNegatives >= c.ActualPositives;
            return result + CompareWithConstant(correct, Math.Max(c.ActualNegatives, c.ActualPositives),
                negative ? "classifying every record as negative" : "classifying every record as positive");
        }

        // Compare with a constant prediction on this test set, without fitting another model.
        private static string CompareWithConstant(int correct, int baseline, string rule)
        {
            int gain = correct - baseline;
            return gain == 0
                ? $" This matches the accuracy of {rule}."
                : $" That is {Math.Abs(gain):N0} {(gain > 0 ? "more" : "fewer")} than {rule}.";
        }

        // Precision groups predictions by the assigned label. Recall groups records by their actual label.
        internal static string ClassRate(SharedClassConfusionMatrix c, int index)
        {
            bool positive = index < 2;
            bool precision = index is 0 or 2;
            string label = positive ? "positive" : "negative";
            int predicted = positive ? c.PredictedPositives : c.PredictedNegatives;
            int actual = positive ? c.ActualPositives : c.ActualNegatives;
            int correct = positive ? c.TruePositives : c.TrueNegatives;
            if (precision && predicted == 0)
                return $"The model made no {label} predictions. The test cannot establish how reliable that label is.";
            if (!precision && actual == 0)
                return $"The test contained no {label} cases. It cannot establish how often the model detects this class.";

            if (precision)
            {
                if (predicted == 1)
                    return $"The only {label} prediction was {(correct == 1 ? "correct" : "incorrect")}. One prediction gives little evidence about reliability.";
                if (correct == 0)
                    return positive
                        ? $"All {predicted:N0} positive predictions were false alarms. No alert identified a positive case."
                        : $"All {predicted:N0} negative predictions were incorrect. Every unflagged record was positive.";
                if (correct == predicted)
                    return $"All {predicted:N0} {label} predictions were correct. " +
                        (positive ? "No negative record triggered a false alarm." : "No positive case went undetected.");

                int errors = predicted - correct;
                string result = $"Of {predicted:N0} {label} predictions, {correct:N0} {(correct == 1 ? "was" : "were")} correct.";
                return positive
                    ? result + $" The {Number(errors, "false alarm")} made up {(double)errors / predicted:P2} of all alerts."
                    : result + $" The unflagged records included {Number(errors, "missed positive case")}.";
            }

            if (actual == 1)
                return $"The model {(correct == 1 ? "recognized" : "misclassified")} the only {label} case. One case gives limited evidence about recall.";
            if (correct == actual)
                return positive
                    ? $"The model detected all {Number(actual, "positive case")}. Every positive case triggered an alert."
                    : $"The model classified all {Number(actual, "negative case")} correctly. No false alarms occurred.";
            if (positive)
                return $"The model detected {correct:N0} of {actual:N0} positive cases. " +
                    $"Reviewing only flagged records would leave {Number(c.FalseNegatives, "case")} undetected.";
            return $"The model correctly classified {correct:N0} of {actual:N0} negative cases. " +
                $"The remaining {Number(c.FalsePositives, "case")} would trigger unnecessary review.";
        }

        // A message accepted as ham reaches the inbox. A flagged message goes to spam.
        internal static string TextualSmsClassMetric(MetricId id, SharedClassConfusionMatrix c) => id switch
        {
            MetricId.Npv => $"The filter accepted {Number(c.PredictedNegatives, "message")} as ham. " +
                (c.FalseNegatives == 0 ? "Only genuine messages would reach the inbox."
                    : c.TrueNegatives == 0 ? "Every message in the inbox would be spam."
                    : $"The inbox would contain {Number(c.TrueNegatives, "genuine message")} and {Number(c.FalseNegatives, "spam message")}."),
            MetricId.Tnr when c.ActualNegatives == 1 => c.FalsePositives == 0
                ? "The only genuine message would reach the inbox. One message gives limited evidence about ham recall."
                : "The filter flagged the only genuine message. It would go to the spam folder.",
            MetricId.Tnr when c.FalsePositives == 0 =>
                $"The filter accepted all {c.ActualNegatives:N0} genuine messages. " +
                (c.TruePositives > 0 ? "With no false alarms, spam precision also reached 100%."
                                    : "No messages triggered alerts, so spam precision is undefined."),
            MetricId.Tnr => $"The filter accepted {c.TrueNegatives:N0} of {c.ActualNegatives:N0} genuine messages. " +
                $"The remaining {Number(c.FalsePositives, "message")} would go to the spam folder.",
            MetricId.Ppv => $"The filter flagged {Number(c.PredictedPositives, "message")}. " +
                (c.FalsePositives == 0 ? "Every alert correctly identified spam on this test."
                    : c.TruePositives == 0 ? "Every alert was a false alarm."
                    : $"The spam folder would contain {Number(c.TruePositives, "spam message")} and {Number(c.FalsePositives, "genuine message")}."),
            MetricId.Tpr when c.ActualPositives == 1 => c.FalseNegatives == 0
                ? "The filter detected the only spam message. One message gives limited evidence about spam recall."
                : "The filter missed the only spam message. It would reach the inbox.",
            MetricId.Tpr when c.FalseNegatives == 0 =>
                $"The filter detected all {c.ActualPositives:N0} spam messages. None would reach the inbox.",
            MetricId.Tpr => $"The filter detected {c.TruePositives:N0} of {c.ActualPositives:N0} spam messages. " +
                $"The remaining {Number(c.FalseNegatives, "message")} would reach the inbox.",
            _ => throw new ArgumentOutOfRangeException(nameof(id))
        };

        internal static string CompareClasses(SharedClassConfusionMatrix c, bool precision)
        {
            if ((precision ? c.PositivePrecision : c.PositiveRecall) is not double pos ||
                (precision ? c.NegativePrecision : c.NegativeRecall) is not double neg)
                return "One class has no observations for this measure. Its rate cannot be compared with the other class.";
            bool equal = pos.ToString("P2") == neg.ToString("P2");
            if (precision)
            {
                string insight = equal ? "Both rates match after rounding."
                    : pos < neg ? "A larger share of positive predictions was incorrect."
                                : "A larger share of negative predictions was incorrect.";
                return $"Precision was {pos:P2} for positive and {neg:P2} for negative predictions. {insight}";
            }
            string outcome = equal ? "Both rates match after rounding."
                : pos < neg ? "The model missed a larger share of positives."
                            : "The model misclassified a larger share of negatives.";
            return $"Recall was {pos:P2} for positive and {neg:P2} for negative cases. {outcome}";
        }

        internal static string F1(SharedClassConfusionMatrix c, bool spam)
        {
            var (tp, fn, fp, _) = c;
            if (c.ActualPositives == 0)
                return spam ? "The test contained no spam. A zero F1 here cannot establish how well the filter detects spam."
                            : "The test contained no positive cases. A zero F1 here cannot establish how well the model detects them.";
            if (tp == 0)
                return spam ? "The filter missed every spam message. With no correct spam alerts, F1 fell to zero."
                            : "The model missed every positive case. With no true positives, F1 fell to zero.";
            if (c.Incorrect == 0)
                return spam ? "The filter caught all spam without flagging genuine messages. Both precision and recall reached 100%."
                            : "The model found all positives without a false alarm. Both precision and recall reached 100%.";
            if (fp == 0)
                return spam ? $"The filter missed {Number(fn, "spam message")} without flagging any genuine messages. Recall alone reduced F1."
                            : $"The model missed {Number(fn, "positive case")} without raising a false alarm. Recall alone reduced F1.";
            if (fn == 0)
                return spam ? $"The filter caught all spam but flagged {Number(fp, "genuine message")}. False alarms reduced precision and F1."
                            : $"The model found all positives but raised {Number(fp, "false alarm")}. Precision alone reduced F1.";
            if (fp == fn)
                return $"The model made as many false alarms as misses ({fp:N0} each). Precision, recall and F1 were equal.";
            string main = fp > fn ? (spam ? "genuine messages flagged as spam" : "false alarms")
                                  : (spam ? "missed spam messages" : "missed positives");
            string measure = fp > fn ? "precision" : "recall";
            return $"Of {Number(c.Incorrect, "error")}, {Math.Max(fn, fp):N0} involved {main}. These errors lowered {measure} and F1.";
        }

        internal static string TextualAccuracy(ModelTrainingResult.Textual result, int correct, int total, int[] sizes)
        {
            if (total == 0)
                return "No messages were tested. Overall accuracy cannot be estimated.";

            string report = $"The model classified {correct:N0} of {Number(total, "message")} correctly.";
            if (result.IsSms)
            {
                var c = result.TestCounts;
                bool ham = c.ActualNegatives >= c.ActualPositives;
                return report + CompareWithConstant(correct, Math.Max(c.ActualNegatives, c.ActualPositives),
                    ham ? "marking every message as ham" : "marking every message as spam");
            }
            return report + CompareWithConstant(correct, sizes.Max(), "always predicting the most frequent test class");
        }

        internal static string TextualRecall(double[] rates, ModelTrainingResult.Textual result)
        {
            int weak = Array.IndexOf(rates, rates.Min());
            if (rates.Max() - rates[weak] < 0.00005)
                return $"Recall was close to {rates[weak]:P2} for each class. Giving every class equal weight barely changes the result.";
            if (result.IsSms)
            {
                string gap = PerformanceDescription.FormatPercentagePoints(Math.Abs(rates[0] - rates[1]) * 100);
                return $"The filter recognized {rates[0]:P2} of ham and {rates[1]:P2} of spam. " +
                    (weak == 1 ? $"Spam recall was {gap} lower, reducing the average."
                               : $"Ham recall was {gap} lower, reducing the average.");
            }
            var labels = result.ClassNames;
            string name = labels.Count == rates.Length && labels[weak].Length <= 25 ? $"“{labels[weak]}”" : $"class {weak + 1}";
            return $"The model missed {1 - rates[weak]:P2} of {name} messages. This class reduced the average recall the most.";
        }

        internal static string MacroF1(double score, double lowest, double highest)
        {
            if (score == 1)
                return "Every class scored 100% on F1. The model separated all tested classes without errors.";
            if (highest - lowest < 0.00005)
                return $"Every class scored near {score:P2} on F1. The average represents the individual classes well.";
            return $"Mean F1 was {score:P2}, but the lowest class F1 was {lowest:P2}. The average overstates performance for that class.";
        }

        internal static string LogLoss(double loss, int errors, double errorShare)
        {
            if (loss == 0)
                return "Log loss was zero. The model assigned full probability to every correct label on this test.";
            if (errors == 0)
                return $"All labels were correct, yet log loss was {loss:F4}. The model still showed uncertainty about some labels.";
            return errorShare > 0.5
                ? $"{Number(errors, "misclassified message")} accounted for {errorShare:P1} of log loss. These errors outweighed all correct predictions combined."
                : $"Correctly classified messages accounted for {1 - errorShare:P1} of log loss. Correct labels still carried uncertainty.";
        }

        internal static string MeanF1(SharedClassValidationSummary s, double testF1)
        {
            if (s.ReferenceThreshold != s.Threshold)
                return $"Mean validation F1 was {s.Mean:P2} and test F1 was {testF1:P2}. The scores reflect different thresholds as well as different samples.";
            string result = $"Mean validation F1 was {s.Mean:P2}. Test F1 was {testF1:P2} at the same threshold.";
            if (testF1.ToString("P2") == s.Mean.ToString("P2"))
                return result + " Both scores match after rounding.";
            if (Math.Abs(testF1 - s.Mean) < 0.00005)
                return result + " The difference was less than " + PerformanceDescription.FormatPercentagePoints(0.01) + ".";
            string gap = PerformanceDescription.FormatPercentagePoints(Math.Abs(testF1 - s.Mean) * 100);
            return result + $" The test score was {gap} {(testF1 < s.Mean ? "lower" : "higher")}.";
        }

        internal static string Reference(SharedClassValidationSummary s)
        {
            var c = s.ReferenceCounts;
            if (c.Incorrect == 0)
                return $"At {s.ReferenceThreshold:0.0} all validation labels were correct. Changing the threshold could not improve F1.";

            bool spam = s.MinimumPrecision.HasValue;
            string report = $"At {s.ReferenceThreshold:0.0} the model raised {Number(c.FalsePositives, "false alarm")} and missed {Number(c.FalseNegatives, spam ? "spam message" : "positive")}.";
            int difference = c.FalsePositives - c.FalseNegatives;
            if (difference == 0)
                return report + (spam ? " The alert count matched the spam count." : " The alert count matched the number of positives.");
            string group = spam ? "spam messages" : "positive cases";
            string change = Number(Math.Abs(difference), difference > 0 ? "more alert" : "fewer alert");
            return report + $" Validation had {change} than {group}.";
        }

        internal static string Threshold(SharedClassValidationSummary s, SharedClassConfusionMatrix test)
        {
            if (s.MinimumPrecision is { } target)
            {
                string validation = s.PrecisionTargetMet
                    ? $"Spam precision was {s.SelectedCounts.PositivePrecision:P2} in validation."
                    : $"No threshold met the {target:P0} target, so the reference threshold was retained.";
                if (test.PositivePrecision is not double precision)
                    return validation + " No test message triggered an alert, so test precision is undefined.";
                if (precision < target)
                    return validation + $" With {Number(test.FalsePositives, "false alarm")}, test precision reached {precision:P2}, below the {target:P0} target.";
                if (test.FalseNegatives == 0)
                    return validation + $" Test precision reached {precision:P2} with no missed spam.";
                return validation + $" Test precision reached {precision:P2}, but the filter missed {Number(test.FalseNegatives, "spam message")}.";
            }
            if (s.Comparison is { } comparison)
            {
                string report = comparison.TunedF1.ToString("P2") == comparison.ReferenceF1.ToString("P2")
                    ? "The pooled F1 scores match after rounding."
                    : $"Tuning {(comparison.Improved ? "raised" : "lowered")} pooled F1 from {comparison.ReferenceF1:P2} to {comparison.TunedF1:P2}.";
                if (!comparison.Improved)
                    return report + " The model kept the reference threshold.";
                return s.Threshold == s.ReferenceThreshold
                    ? report + " The reference threshold performed best on the combined validation scores."
                    : report + " The final threshold uses all validation scores.";
            }
            return s.Threshold == s.ReferenceThreshold
                ? "No other threshold improved validation F1. The model kept the original decision rule."
                : $"Validation F1 peaked at {PerformanceDescription.FormatCutoff(s.Threshold)}. The model applies this threshold to new records.";
        }

        internal static string Validation(SharedClassValidationSummary s)
        {
            var before = s.ReferenceCounts;
            var after = s.TunedCounts ?? s.SelectedCounts;
            int hits = after.TruePositives - before.TruePositives;
            int alarms = after.FalsePositives - before.FalsePositives;
            if (s.MinimumPrecision is { } target && !s.PrecisionTargetMet)
                return $"No validation threshold met the {target:P0} precision target. The filter kept the reference threshold.";
            if (hits == 0 && alarms == 0)
                return "The two rules gave the same detection and false alarm counts. Pooled validation F1 was unchanged.";
            string subject = s.MinimumPrecision.HasValue ? "spam message" : "positive";
            string found = hits == 0 ? $"found the same number of {subject}s" :
                $"found {Number(Math.Abs(hits), (hits > 0 ? "more " : "fewer ") + subject)}";
            string cost = alarms == 0 ? "no change in false alarms"
                : Number(Math.Abs(alarms), alarms > 0 ? "more false alarm" : "fewer false alarm");
            string report = $"Tuning {found} with {cost}.";
            if (s.Comparison is { } comparison)
                return report + (comparison.Improved ? " Pooled F1 improved on the outer folds."
                                                     : " Pooled F1 did not improve on the outer folds.");
            if (hits < 0 && alarms == 0)
                return report + " The model missed more cases without reducing false alarms.";
            if (hits == 0 && alarms > 0)
                return report + " More reviews were needed for the same number of detections.";
            if (hits < 0 && alarms < 0)
                return report + " The higher threshold reduced false alarms but missed more cases.";
            if (hits > 0 && alarms > 0)
                return report + " Detecting more cases came at the cost of extra reviews.";
            return report + (hits > 0 ? " Detection improved without extra false alarms." : " The model reduced unnecessary alerts.");
        }

        internal static string Spread(SharedClassValidationSummary s)
        {
            double mean = s.Mean;
            if (s.FoldF1.Count == 1)
                return "Only one fold was evaluated. Its score cannot establish variation across folds.";
            if (s.FoldF1.Min().ToString("P2") == s.FoldF1.Max().ToString("P2"))
                return $"All folds scored {mean:P2} after rounding. F1 varied by less than {PerformanceDescription.FormatPercentagePoints(0.01)}.";
            int lowest = Enumerable.Range(0, s.FoldF1.Count).MinBy(i => s.FoldF1[i]);
            string deviation = PerformanceDescription.FormatPercentagePoints(s.StandardDeviation * 100);
            double points = (mean - s.FoldF1[lowest]) * 100;
            string gap = points < 0.005 ? "less than " + PerformanceDescription.FormatPercentagePoints(0.01)
                                       : PerformanceDescription.FormatPercentagePoints(points);
            return $"Mean F1 was {mean:P2}, with a standard deviation of {deviation} across folds. Fold {lowest + 1} was {gap} below the mean.";
        }

        internal static string Fold(int i, SharedClassValidationSummary s)
        {
            string score = $"F1 was {s.FoldF1[i]:P2} in fold {i + 1}.";
            if (s.FoldCounts.Count != s.FoldF1.Count)
                return score + " The error counts needed to distinguish misses from false alarms are unavailable.";

            var c = s.FoldCounts[i];
            if (c.ActualPositives == 0)
                return score + " This fold contained no positive cases, so it cannot assess detection.";
            bool spam = s.MinimumPrecision.HasValue;
            if (c.Incorrect == 0)
                return score + (spam ? " The filter detected all spam without flagging genuine messages."
                                     : " The model detected every positive case without a false alarm.");
            string misses = Number(c.FalseNegatives, spam ? "missed spam message" : "missed positive");
            string alarms = Number(c.FalsePositives, "false alarm");
            if (c.TruePositives == 0)
                return score + $" The model missed every {(spam ? "spam message" : "positive case")} in this group.";
            if (c.FalsePositives == 0)
                return score + $" With {misses} and no false alarms, recall was lower than precision.";
            if (c.FalseNegatives == 0)
                return score + $" With {alarms} and no misses, precision was lower than recall.";
            if (c.FalseNegatives == c.FalsePositives)
                return score + $" With {alarms} and {misses}, precision and recall were equal.";
            if (s.FoldF1[i] == s.FoldF1.Min() && s.FoldF1.Count(value => value == s.FoldF1[i]) == 1)
                score = $"Fold {i + 1} had the lowest F1 ({s.FoldF1[i]:P2}).";
            return score + $" With {alarms} and {misses}, " +
                (c.FalsePositives > c.FalseNegatives ? "precision was lower than recall." : "recall was lower than precision.");
        }
    }
}
