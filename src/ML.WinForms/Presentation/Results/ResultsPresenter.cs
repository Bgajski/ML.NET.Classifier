using ML.Evaluation;
using ML.WinForms.Presentation.HoverCards;

namespace ML.WinForms.Presentation
{
    internal sealed record ResultView(MetricId Id, string Title)
    {
        internal const string Metrics = "Metrics";
        internal const string Validation = "Validation";
        internal const string Folds = "F1 by fold";
        internal const string Calibration = "Calibration";
        internal const string Importance = "Feature importance";

        internal static IEnumerable<ResultView> Available(ModelTrainingResult result)
        {
            yield return new(MetricId.Metrics, Metrics);
            if (result.Validation != null)
            {
                yield return new(MetricId.Validation, Validation);
                yield return new(MetricId.Fold, Folds);
                if (result.Validation.Calibration != null)
                    yield return new(MetricId.Calibration, Calibration);
            }
            if (result.Importance.Count > 0)
                yield return new(MetricId.Importance, Importance);
        }

        public override string ToString() => Title;
    }

    internal sealed record ResultPresentation(
        ResultView View, IReadOnlyList<MetricRow> Rows, PerformanceHover[] Cards,
        ExplanationSection[] GuideRows, PerformanceHover[] GuideCards, IconId[] GuideIcons);

    /// <summary>
    /// Prepares the table and model guide for one view without accessing any controls.
    /// </summary>
    internal sealed partial class ResultsPresenter(IReadOnlyDictionary<string, Color> featureColors)
    {
        internal ResultPresentation Create(ModelTrainingResult result, ResultView view)
        {
            var (rows, cards) = (result.Validation, view.Id) switch
            {
                ({ } validation, MetricId.Validation) => (ValidationRows(validation), ModelMetricHover.Validation(validation, result)),
                ({ } validation, MetricId.Fold) => (FoldRows(validation), ModelMetricHover.Folds(validation)),
                ({ Calibration: { } report }, MetricId.Calibration) => CalibrationRows(report, result),
                (_, MetricId.Importance) => ImportanceRows(result.Importance, result.IsSms, !result.IsTwoClass),
                (_, MetricId.Metrics) => TestRows(result),
                _ => throw new ArgumentOutOfRangeException(nameof(view))
            };

            var summary = SummarizeResults(view, result, rows, cards);
            var guide = DescribeResults(view.Id, result);

            // General guidance opens the view summary. Specific terms open their calculation.
            PerformanceHover GuideCard(GuideLine line)
            {
                if (line.Id == MetricId.ConfidenceInterval)
                    return ModelMetricHover.ConfidenceIntervals(result, cards);
                if (view.Id == MetricId.Fold && result.Validation is { } validation)
                {
                    if (line.Id == MetricId.F1)
                        return cards[Enumerable.Range(0, cards.Length).MinBy(i => validation.FoldF1[i])];
                    string note = line.Id == MetricId.F1Deviation
                        ? MetricResultNotes.Spread(validation)
                        : $"Each of the {validation.Rows:N0} validation examples was scored once by a model trained on the other four folds. This estimates performance on unseen data.";
                    return summary with { Id = line.Id, Title = line.Title, Swatch = InterfaceTheme.Reference, Explanation = note };
                }
                if (view.Id == MetricId.Importance)
                    return ImportanceExample(line.Id, result.Importance, cards, summary);
                if (line.Id == MetricId.Band && result.Validation?.Calibration is { } report)
                {
                    // The first two cards are Brier score and ECE. Use the largest observed gap as the example.
                    int idx = Enumerable.Range(0, report.Bands.Count).MaxBy(i => Math.Abs(report.Bands[i].Gap));
                    return cards[idx + 2];
                }
                return cards.FirstOrDefault(card => card.Id == line.Id) ?? summary;
            }

            return new(view, rows, cards,
                [.. guide.Select(line => new ExplanationSection(line.Title, line.Text))],
                [summary, .. guide.Select(GuideCard)],
                [InterfaceIcons.ForMetric(view.Id), .. guide.Select(line => InterfaceIcons.ForMetric(line.Id))]);
        }

        private static (IReadOnlyList<MetricRow> Rows, PerformanceHover[] Cards) TestRows(ModelTrainingResult result)
        {
            if (result is ModelTrainingResult.Textual text)
                return (ModelDescription.GetTextualMetrics(text),
                    ModelMetricHover.Textual(text));

            if (result is not ModelTrainingResult.Binary { Model: var model })
                throw new InvalidOperationException("Unknown result type.");

            return (ModelDescription.GetBinaryMetrics(model), ModelMetricHover.Binary(model.Counts, result.Intervals));
        }

        private static MetricRow[] FoldRows(SharedClassValidationSummary summary)
        {
            return summary.FoldF1
                .Select((value, index) => new MetricRow(
                    $"Fold {index + 1} F1", $"{value:P2}", "F1 for this validation group at the reference threshold."))
                .ToArray();
        }

        private static MetricRow[] ValidationRows(SharedClassValidationSummary summary)
        {
            return
            [
                new("Mean F1", $"{summary.Mean:P2}",
                    "Average F1 at the reference threshold.",
                    "Average F1 across five folds."),
                new("F1 std. dev.", PerformanceDescription.FormatPercentagePoints(summary.StandardDeviation * 100),
                    "Sample standard deviation of fold F1.",
                    "Variation across validation folds."),
                new("Reference threshold", $"{summary.ReferenceThreshold:0.0}",
                    "Fixed threshold for all five F1 scores.",
                    "Common threshold for all folds."),
                new("Selected threshold", PerformanceDescription.FormatCutoff(summary.Threshold),
                    "Decision threshold selected during validation.",
                    "Threshold for the final model.")
            ];
        }
    }
}
