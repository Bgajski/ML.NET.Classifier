using System.Windows.Forms.DataVisualization.Charting;
using ML.Evaluation;
using ML.Models;
using ML.Visualization;

namespace ML.WinForms.Presentation.HoverCards
{
    /// <summary>
    /// links chart points to their metrics in the performance table
    /// </summary>
    internal static class PerformanceHoverBinding
    {
        /// <summary>
        /// shares each precision or recall calculation across its bar, legend entry and table row
        /// </summary>
        internal static void BinaryClassMetrics(
            Chart chart,
            MetricTable table,
            Explanation description,
            SharedClassConfusionMatrix counts)
        {
            for (int measure = 0; measure < 2; measure++)
            {
                for (int group = 0; group < 2; group++)
                {
                    int row = group * 2 + measure;
                    var point = chart.Series[group].Points[measure];
                    var tip = PerformanceHover.ClassMetric(row, description.WorkedMetrics[row], point.Color, counts);
                    point.Tag = tip;
                    var item = chart.Legends[0].CustomItems[measure * 2 + group];
                    item.Tag = tip;
                    item.ToolTip = tip.PlainText;
                    if (table.Icons is { } icons)
                        SetLegendIcon(chart, item, tip, icons);
                    point.ToolTip = point.LabelToolTip = tip.PlainText;
                    table.SetHover(row, tip);
                }

                // allow comparison from the axis label even when a bar has zero height
                var label = chart.Series[0].Points[measure].AxisLabel;
                var comparison = new PerformanceHover(measure == 0 ? MetricId.Precision : MetricId.Recall,
                    label, chart.Series[0].Points[measure].Color, MetricResultNotes.CompareClasses(counts, measure == 0),
                    new("Positive class", table.Metrics[measure].Value),
                    new("Negative class", table.Metrics[measure + 2].Value));
                chart.ChartAreas[0].AxisX.CustomLabels.Add(new CustomLabel(
                    measure + 0.5, measure + 1.5, label, 0, LabelMarkStyle.None)
                {
                    Tag = comparison,
                    ToolTip = comparison.PlainText
                });
            }
        }

        private static void SetLegendIcon(Chart chart, LegendItem item, PerformanceHover tip, InterfaceIcons icons)
        {
            // The legend follows bar order, which differs from the order of the table rows.
            var id = InterfaceIcons.ForMetric(tip.Id);
            var ink = SystemInformation.HighContrast ? ChartPalette.Ink : tip.Swatch;
            string name = $"Metric-{id}-{ink.ToArgb():X8}";
            if (chart.Images.FindByName(name) == null)
            {
                // NamedImage owns its bitmap. Reuse one copy across chart changes and
                // let the chart scale the 18-unit icon to the screen or export DPI.
                const int scale = 3;
                var image = (Bitmap)icons.Get(id, 18 * scale, tint: ink).Clone();
                image.SetResolution(96 * scale, 96 * scale);
                chart.Images.Add(new NamedImage(name, image));
            }

            item.Cells.Clear();
            item.Cells.Add(new LegendCell(LegendCellType.Image, name, ContentAlignment.MiddleCenter)
            {
                ImageSize = Size.Empty, Margins = new(0, 0, 0, 35), Tag = tip, ToolTip = item.ToolTip
            });
            item.Cells.Add(new LegendCell(LegendCellType.Text, item.Name, ContentAlignment.MiddleLeft)
            {
                Margins = new(0, 0, 0, 0), Tag = tip, ToolTip = item.ToolTip
            });
        }

        /// <summary>
        /// keeps matrix cells in row order and groups SMS precision and recall by class
        /// </summary>
        internal static void Confusion(
            Chart chart, MetricTable table, Explanation description, ModelTrainingResult result,
            SharedClassConfusionMatrix counts)
        {
            var points = chart.Series[0].Points;
            for (int row = 0; row < points.Count; row++)
            {
                var point = points[row];
                var tip = PerformanceHover.Confusion(row, description.WorkedMetrics[row], point.Color, result, counts);
                point.Tag = tip;
                chart.Annotations[row].Tag = tip;
                table.SetHover(row, result.IsSms
                    ? PerformanceHover.TextualSmsMetric(row, table.Metrics[row], counts)
                    : tip);
            }
        }

        /// <summary>
        /// shows rates for individual ROC points and AUC for the full curve
        /// </summary>
        internal static void Roc(Chart chart, MetricTable table, SharedClassConfusionMatrix counts)
        {
            // bind both the curve and the separate marker series
            foreach (var series in chart.Series.Take(2))
                series.Tag = new Curve(point => PerformanceHover.RocPoint(
                    series.Color, point.XValue, point.YValues[0], counts).WithCutoff("Ranking threshold", point.Tag as float?));
            chart.Series[2].Tag = PerformanceHover.RandomRanking(chart.Series[2].Color, counts);
            var auc = table.Metrics[0];
            table.SetHover(0, new PerformanceHover(MetricId.RocAuc, auc.Label, InterfaceTheme.Red, auc.Explanation,
                new PerformanceHoverRow("Area under ROC curve", auc.Value)));
        }

        /// <summary>
        /// distinguishes the selected prediction threshold from other PR points and the baseline
        /// </summary>
        internal static void PrecisionRecall(
            Chart chart,
            MetricTable table,
            SharedClassPrecisionRecallData data,
            ModelTrainingResult result,
            SharedClassPrecisionRecallPoint? selected,
            SharedClassConfusionMatrix current,
            double? decisionCutoff)
        {
            bool usesProbability = result.UsesProbabilityThreshold;
            PerformanceHover RankedPoint(Color color, SharedClassPrecisionRecallPoint point) =>
                PerformanceHover.PrecisionRecallPoint(color, result, point, current)
                    .WithCutoff("Ranking threshold", data.CutoffAt(point), "ranking score");

            var curve = chart.Series[0];
            curve.Tag = new Curve(point => RankedPoint(curve.Color, (SharedClassPrecisionRecallPoint)point.Tag));

            var average = table.Metrics[0];
            table.SetHover(0, new PerformanceHover(MetricId.AveragePrecision, average.Label, curve.Color, average.Explanation,
                new("Average precision", average.Value), new("Target", result.Target)));

            var reference = table.Metrics[1];
            var baselineSeries = chart.Series["Baseline"];
            var baseline = new PerformanceHover(MetricId.BaselinePrecision, reference.Label, baselineSeries.Color, reference.Explanation,
                new("Expected precision", reference.Value),
                new("Target / all records", $"{data.Positives:N0} / {data.Total:N0}"));
            baselineSeries.Tag = baseline;
            table.SetHover(1, baseline);

            var markers = chart.Series["PR Points"];
            foreach (var marker in markers.Points)
            {
                var point = (SharedClassPrecisionRecallPoint)marker.Tag;
                marker.Tag = point == selected
                    ? PerformanceHover.ModelResult(marker.Color, result, point, current)
                        .WithCutoff(usesProbability ? "Probability threshold" : "Score threshold", decisionCutoff,
                            usesProbability ? "probability" : "score")
                    : RankedPoint(marker.Color, point);
            }
        }

        /// <summary>
        /// ties every summary row and the random comparison to the highlighted spam review
        /// </summary>
        internal static void TextualSmsGains(
            (Series Ham, Series Spam, Series Baseline) curves, MetricTable table, TextualSmsGainPoint review)
        {
            void BindCurve(Series series, bool isSpam) =>
                series.Tag = new Curve(point => PerformanceHover.TextualSmsGain(
                    point.MarkerStyle == MarkerStyle.Circle ? point.MarkerColor : series.Color,
                    series.Name, (TextualSmsGainPoint)point.Tag, isSpam));

            BindCurve(curves.Ham, isSpam: false);
            BindCurve(curves.Spam, isSpam: true);
            curves.Baseline.Tag = PerformanceHover.RandomSelection(curves.Baseline.Color, review);
            for (int i = 0; i < table.Metrics.Count; i++)
                table.SetHover(i, PerformanceHover.TextualSmsReview(i, table.Metrics[i], review));
        }

        /// <summary>
        /// finds the card from the chart element or the selected point in its series
        /// </summary>
        internal static PerformanceHover? Resolve(HitTestResult? hit)
        {
            if (hit == null)
                return null;

            if (hit.Object is ChartElement { Tag: PerformanceHover tip })
                return tip;

            if (hit.ChartElementType is not (ChartElementType.DataPoint or ChartElementType.DataPointLabel) ||
                hit.Series is not { } series || hit.PointIndex < 0 || hit.PointIndex >= series.Points.Count)
                return null;

            var point = series.Points[hit.PointIndex];
            return series.Tag switch
            {
                Curve curve => curve.At(point),
                PerformanceHover baseline => baseline,
                _ => point.Tag as PerformanceHover
            };
        }

        /// <summary>
        /// reuses the last calculation while the pointer stays on the same point
        /// </summary>
        private sealed class Curve(Func<DataPoint, PerformanceHover> create)
        {
            private DataPoint? _last;
            private PerformanceHover? _tip;

            public PerformanceHover At(DataPoint point)
            {
                if (_tip != null && ReferenceEquals(point, _last))
                    return _tip;

                _last = point;
                _tip = create(point);
                return _tip;
            }
        }
    }
}
