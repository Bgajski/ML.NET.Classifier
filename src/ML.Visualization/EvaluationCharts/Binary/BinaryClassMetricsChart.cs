using System.Windows.Forms.DataVisualization.Charting;
using ML.Models;

namespace ML.Visualization
{
    /// <summary>
    /// compares precision and recall for both classes
    /// </summary>
    public static class BinaryClassMetricsChart
    {
        /// <summary>
        /// plots the four rates at the selected decision threshold
        /// </summary>
        public static void Show(SharedClassConfusionMatrix counts, Chart chart)
        {
            var area = EvaluationChartStyle.Prepare(chart, "", "");
            EvaluationChartStyle.UsePercentages(area.AxisY);
            ChartStyle.UseCategories(area.AxisX);

            // order legend entries by bar position and table rows by class
            var positive = AddClass(chart, "Positive class", ChartPalette.PositivePrecision);
            var negative = AddClass(chart, "Negative class", ChartPalette.NegativePrecision);
            var legend = chart.Legends[0];
            legend.TableStyle = LegendTableStyle.Wide;
            AddMetric(positive, "Precision", "PPV (+)", counts.PositivePrecision, ChartPalette.PositivePrecision);
            AddMetric(negative, "Precision", "NPV (-)", counts.NegativePrecision, ChartPalette.NegativePrecision);
            AddMetric(positive, "Recall", "TPR (+)", counts.PositiveRecall, ChartPalette.PositiveRecall);
            AddMetric(negative, "Recall", "TNR (-)", counts.NegativeRecall, ChartPalette.NegativeRecall);
            chart.Invalidate();

            void AddMetric(Series series, string measure, string label, double? value, Color color)
            {
                // keep a measured zero distinct from a rate with no observations
                string rate = value?.ToString("P2") ?? "-";
                string tooltip = $"{series.Name} | {measure} | {label}\n{rate}";
                series.Points.Add(new DataPoint(series.Points.Count + 1, value ?? 0)
                {
                    AxisLabel = measure,
                    Label = value.HasValue ? string.Empty : "-",
                    Color = color,
                    ToolTip = tooltip,
                    LabelToolTip = tooltip
                });
                legend.CustomItems.Add(new LegendItem
                {
                    Name = label,
                    Color = color,
                    ImageStyle = LegendImageStyle.Rectangle,
                    ToolTip = tooltip
                });
            }
        }

        private static Series AddClass(Chart chart, string name, Color color)
        {
            var series = new Series(name)
            {
                ChartType = SeriesChartType.Column,
                Color = color,
                IsVisibleInLegend = false,
                IsValueShownAsLabel = false
            };
            series["PointWidth"] = "0.84";
            series["DrawSideBySide"] = "True";
            chart.Series.Add(series);
            return series;
        }
    }
}
