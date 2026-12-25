using System.Text.RegularExpressions;
using ML.Evaluation;
using ML.Models;
using ML.WinForms.Presentation.HoverCards;
using static ML.WinForms.Presentation.PerformanceDescription;

namespace ML.WinForms.Presentation
{
    internal sealed partial class ResultsPresenter
    {
        /// <summary>
        /// shows overall calibration and the probability bands containing validation rows
        /// </summary>
        private static (IReadOnlyList<MetricRow> Rows, PerformanceHover[] Cards) CalibrationRows(
            SharedClassCalibrationMetrics report, ModelTrainingResult result)
        {
            var rows = new List<MetricRow>();
            var cards = new List<PerformanceHover>();

            string brier = $"{report.BrierScore:F4}";
            bool records = result is ModelTrainingResult.Binary;
            bool sms = result.IsSms;
            string items = records ? "records" : "messages";
            string outcome = result switch
            {
                ModelTrainingResult.Binary => "positive",
                { IsSms: true } => "spam",
                _ when result.Target.Length <= 16 => $"in class “{result.Target}”",
                _ => "in the target class"
            };
            string error = ProbabilityComparison(report, sms);
            string validation = records || sms ? "Five-fold validation" : $"Five-fold validation ({result.Target})";
            rows.Add(new MetricRow("Brier score", brier, error, validation));
            cards.Add(new PerformanceHover(MetricId.Brier, "Brier score", InterfaceTheme.Loss, error,
                new("Brier score", brier),
                new(sms ? "Mean spam probability" : "Mean probability", $"{report.MeanProbability:P2}"),
                new(sms ? "Observed spam rate" : "Observed rate", $"{report.ObservedRate:P2}"),
                new(sms ? "Ham + spam" : "Validation rows", $"{report.Count:N0}")));

            string ece = FormatPercentagePoints(report.ExpectedCalibrationError * 100);
            string average = CalibrationSummary(report, items, outcome);
            rows.Add(new MetricRow("Mean gap (ECE)", ece, average, "Mean absolute gap weighted by band size."));
            cards.Add(new PerformanceHover(MetricId.Ece, "Mean gap (ECE)", InterfaceTheme.Loss, average,
                new("Mean gap", ece),
                new("Bands used", $"{report.Bands.Count} of {SharedClassCalibrationMetrics.BandCount}"),
                new("Validation rows", $"{report.Count:N0}")));

            foreach (var band in report.Bands)
            {
                string range = BandRange(band);
                string gap = FormatPercentagePoints(band.Gap * 100, signed: true);
                string caption = $"Predicted {band.MeanProbability:P2} vs observed {band.ObservedRate:P2}";
                double difference = Math.Round(band.Gap * 100, 2, MidpointRounding.AwayFromZero);
                string meaning = BandSummary(band, report.Count, outcome, items, difference);
                rows.Add(new MetricRow(range, gap, meaning, caption));
                var color = difference > 0 ? InterfaceTheme.Cutoff : InterfaceTheme.Reference;
                cards.Add(new PerformanceHover(MetricId.Band, range, color, meaning,
                    new("Prediction gap", gap),
                    new("Mean probability", $"{band.MeanProbability:P2}"),
                    new("Observed rate", $"{band.ObservedRate:P2}"),
                    new("Target / total", $"{band.Positives:N0} / {band.Count:N0}")));
            }

            return (rows, cards.ToArray());
        }

        private static string ProbabilityComparison(SharedClassCalibrationMetrics report, bool sms)
        {
            // Giving every case the same probability p (the observed rate) gives a Brier score of p(1-p).
            double reference = report.ObservedRate * (1 - report.ObservedRate);
            string result = sms
                ? $"Assigning the same spam probability ({report.ObservedRate:P2}) to all ham and spam messages would score {reference:F4}."
                : $"Using the observed rate ({report.ObservedRate:P2}) for all rows would give a Brier score of {reference:F4}.";
            if (report.BrierScore.ToString("F4") == reference.ToString("F4"))
                return result + " The model matched this baseline at the displayed precision.";
            return result + (report.BrierScore < reference
                ? " The model reduced the mean squared error."
                : " The model increased the mean squared error.");
        }

        private static string CalibrationSummary(SharedClassCalibrationMetrics report, string items, string outcome)
        {
            int high = report.Bands.Count(b => b.Gap >= 0.00005);
            int low = report.Bands.Count(b => b.Gap <= -0.00005);
            if (high + low == 0)
                return $"Every band was within {FormatPercentagePoints(0.01)} of its observed rate. The estimates closely matched class frequencies.";
            if (report.Bands.Count == 1)
                return "All predictions fell in one band. These data cannot show how accurate probabilities are outside it.";

            string result = $"The mean gap was {FormatPercentagePoints(report.ExpectedCalibrationError * 100)}.";
            if (high == 0 || low == 0)
            {
                string direction = high > 0 ? "overestimated" : "underestimated";
                string bands = high + low == report.Bands.Count ? "every band" : $"{high + low} of {report.Bands.Count} bands";
                return $"{result} The model {direction} how often {items} were {outcome} in {bands}.";
            }

            // Weight by group size to identify the largest contribution to ECE.
            var largest = report.Bands.MaxBy(b => b.Count * Math.Abs(b.Gap))!;
            string bias = largest.Gap > 0 ? "Overestimation" : "Underestimation";
            return $"{result} {bias} in the {BandRange(largest)} band contributed most to the gap.";
        }

        private static string BandSummary(SharedClassCalibrationMetrics.Band band, int total,
            string outcome, string items, double difference)
        {
            // Use the unrounded gap. Small bands may have large local errors but little influence on ECE.
            double points = 100 * Math.Abs(band.Gap) * band.Count / total;
            string contribution = points < 0.005
                ? $"less than {FormatPercentagePoints(0.01)}"
                : FormatPercentagePoints(points);
            if (band.Count == 1)
                return $"This band contributed {contribution} to ECE. One observation cannot establish a typical rate for this band.";

            string actual = band.Positives == band.Count ? $"All {band.Count:N0} {items}"
                : $"{band.Positives:N0} of {band.Count:N0} {items}";
            string verb = band.Positives == 1 ? "was" : "were";
            string observed = $"{actual} {verb} {outcome}.";
            if (difference == 0)
                return $"{observed} The gap was below {FormatPercentagePoints(0.01)}, so this band contributed {contribution} to ECE.";

            string direction = difference > 0 ? "overestimate" : "underestimate";
            return $"{observed} The {direction} in this band contributed {contribution} to the overall ECE.";
        }

        private static string BandRange(SharedClassCalibrationMetrics.Band band)
        {
            int width = 100 / SharedClassCalibrationMetrics.BandCount;
            return $"{band.Index * width}%-{(band.Index + 1) * width}%";
        }

        private (IReadOnlyList<MetricRow> Rows, PerformanceHover[] Cards) ImportanceRows(
            IReadOnlyList<FeatureImportance> features, bool sms, bool multiclass = false)
        {
            var rows = new List<MetricRow>();
            var cards = new List<PerformanceHover>();
            foreach (var feature in features)
            {
                // match the explanation and color to the displayed change
                double displayed = feature.LogLossIncrease is double deltaLoss
                    ? Math.Round(deltaLoss, 5, MidpointRounding.AwayFromZero)
                    : Math.Round(feature.Decrease * 100, 2, MidpointRounding.AwayFromZero);
                if (!featureColors.TryGetValue(feature.Name, out var color))
                    color = displayed > 0 ? InterfaceTheme.Feature : InterfaceTheme.Reference;

                string decrease = FormatPercentagePoints(feature.Decrease * 100, signed: true);
                if (feature.LogLossIncrease is double change)
                {
                    string delta = change.ToString("+0.00000;-0.00000;0.00000");
                    string label = PatternLabel(feature);
                    string loss = TextualImportanceSummary(feature, label, displayed, sms, multiclass);
                    rows.Add(new MetricRow(label, delta, loss, $"{feature.Kind} (Δ log loss)"));
                    cards.Add(new PerformanceHover(MetricId.LogLossIncrease, label, color, loss,
                        new("Original log loss", $"{feature.OriginalLogLoss:F5}"),
                        new($"Mean of {feature.Repeats} shuffles", $"{feature.ShuffledLogLoss:F5}"),
                        new("Δ log loss", delta),
                        new(multiclass ? "Macro F1 drop" : "F1 drop", decrease)));
                    continue;
                }

                string explanation = BinaryImportanceSummary(feature, displayed);
                rows.Add(new MetricRow(feature.Name, decrease, explanation, $"{feature.Kind} (F1 decrease)"));
                cards.Add(new PerformanceHover(MetricId.F1Decrease, feature.Name, color, explanation,
                    new("Original F1", $"{feature.Baseline:P2}"),
                    new($"Mean of {feature.Repeats} shuffles", $"{feature.Shuffled:P2}"),
                    new("F1 decrease", decrease),
                    new("Shuffle SD", FormatPercentagePoints(feature.Deviation * 100))));
            }
            return (rows, cards.ToArray());
        }

        private static string BinaryImportanceSummary(FeatureImportance feature, double change)
        {
            string name = feature.Name switch
            {
                "DiabetesPedigreeFunction" => "DPF",
                "BloodPressure" => "blood pressure",
                "SkinThickness" => "skin thickness",
                "Pregnancies" => "pregnancy counts",
                "Glucose" or "Insulin" or "Age" => feature.Name.ToLowerInvariant(),
                "BMI" => "BMI",
                _ => "this feature"
            };
            int drops = feature.F1Drops, gains = feature.F1Gains;
            if (drops > 0 && gains > 0)
            {
                string result = $"Shuffling {name} lowered F1 in {drops} of {feature.Repeats} runs and raised it in {gains}.";
                if (change == 0)
                    return result + " The changes offset each other on average.";
                string effect = change > 0 ? "drop" : "gain";
                return result + $" The average {effect} of {FormatPercentagePoints(Math.Abs(change))} did not hold across runs.";
            }
            if (change == 0)
                return $"Shuffling {name} made little difference to mean F1. This test showed no clear benefit from the original values.";

            int changed = drops + gains;
            if (changed < feature.Repeats)
                return $"Shuffling {name} {(drops > 0 ? "lowered" : "raised")} F1 in {changed} of {feature.Repeats} runs. " +
                    (drops > 0 ? "The remaining shuffles left F1 unchanged."
                               : "The original values showed no advantage in these runs.");
            if (change > 0)
                return $"Shuffling {name} lowered F1 in all {feature.Repeats} runs. The model relied on these values in this test.";
            return $"Shuffling {name} raised F1 in {gains} of {feature.Repeats} runs. There was no clear benefit from the original values.";
        }

        private static string PatternLabel(FeatureImportance feature)
        {
            if (feature.Kind != "Character pattern")
                return feature.Name;

            // Keep runs of literal characters together and name each boundary in reading order.
            var parts = Regex.Split(feature.Name, "([·‹›])");
            return string.Join(" + ", parts.Where(part => part.Length > 0).Select(part => part switch
            {
                "·" => "space",
                "‹" => "start",
                "›" => "end",
                _ => part
            }));
        }

        private static string TextualImportanceSummary(FeatureImportance feature, string label, double lossChange, bool sms, bool multiclass)
        {
            double change = Math.Round(feature.Decrease * 100, 2, MidpointRounding.AwayFromZero);
            string pattern = label.Length <= 20 ? $"“{label}”" : "this pattern";
            string loss = lossChange > 0 ? "raised" : lossChange < 0 ? "lowered" : "barely changed";
            if (sms && feature.SmsTrainingRates is { } rates)
            {
                string frequency = $"In training, {pattern} appeared in {rates.Ham:P2} of ham and {rates.Spam:P2} of spam.";
                string impact = feature.F1Drops + feature.F1Gains == 0 ? $"Spam F1 stayed at {feature.Baseline:P2}."
                    : feature.F1Drops > 0 && feature.F1Gains > 0 ? "The effect on spam F1 varied."
                    : change > 0 ? "Mean spam F1 fell." : change < 0 ? "Mean spam F1 rose." : "Mean spam F1 barely changed.";
                return $"{frequency} Shuffling it {loss} test log loss. {impact}";
            }
            string score = multiclass ? "macro F1" : sms ? "spam F1" : "F1";
            if (lossChange == 0 && change == 0)
                return $"Shuffling {pattern} barely changed {score} or log loss. This test showed no clear benefit from this pattern alone.";

            if (feature.F1Drops + feature.F1Gains == 0)
            {
                string effect = lossChange > 0 ? "improved" : "worsened";
                return $"Shuffling {pattern} {loss} log loss. The pattern {effect} probability estimates on average. " +
                    $"{char.ToUpperInvariant(score[0])}{score[1..]} stayed at {feature.Baseline:P2}.";
            }
            string f1 = change > 0 ? $"lowered {score}" : change < 0 ? $"raised {score}" : $"barely changed {score}";
            string result = $"Shuffling {pattern} {loss} log loss and {f1}.";
            if (feature.F1Drops > 0 && feature.F1Gains > 0)
                return result + " The effect on F1 varied across shuffles.";
            if (lossChange * change < 0)
                return result + (lossChange > 0 ? " The original values gave lower log loss but lower F1."
                                                : " The original values gave higher F1 but higher log loss.");
            if (lossChange == 0)
                return result + (change > 0 ? " The original values gave a higher test F1."
                                            : " The original values gave a lower test F1.");
            return result + (lossChange > 0 ? " The pattern improved probability estimates on this test."
                                            : " The original values gave a higher test log loss.");
        }
    }
}
