using System.Windows.Forms.DataVisualization.Charting;
using ML.Data;

namespace ML.Visualization
{
    /// <summary>
    /// displays the label distribution in the CSV preview
    /// </summary>
    public class TextualDataSetChart
    {
        private static readonly Color[] Colors =
        [
            ChartPalette.Ham, ChartPalette.Spam,
            Color.FromArgb(154, 80, 0), Color.FromArgb(0, 88, 62),
            Color.FromArgb(92, 35, 140), Color.FromArgb(155, 41, 95),
            Color.FromArgb(0, 92, 101), Color.FromArgb(83, 103, 9),
            Color.FromArgb(112, 65, 50), Color.FromArgb(64, 89, 104)
        ];

        /// <summary>
        /// draws the pie chart from the preview counts
        /// </summary>
        public void DisplayDataOnChart(Chart chart, TextualClassStatistics distribution, SeriesChartType chartType)
        {
            if (chartType != SeriesChartType.Pie)
                throw new ArgumentOutOfRangeException(nameof(chartType));

            var area = ChartStyle.Prepare(chart);
            // keep the existing SMS diameter and the full area for other labels
            float diameter = distribution.Sms != null ? 72f : 100f;
            float margin = (100f - diameter) / 2;
            area.InnerPlotPosition = new ElementPosition(margin, margin, diameter, diameter);
            DataSetChartLayout.Attach(chart, area);

            var legend = chart.Legends[0];
            var series = new Series(distribution.ColumnName)
            {
                ChartType = chartType,
                YValueType = ChartValueType.Int32,
                IsValueShownAsLabel = false,
                IsVisibleInLegend = false,
                BorderWidth = 1,
                BorderColor = Color.White
            };
            series["PieLabelStyle"] = "Disabled";

            if (distribution.Sms is { } sms)
            {
                AddSlice("Ham", sms.Ham.Count, Colors[0], new TextualSmsHover(sms, Colors[0], Colors[1], false));
                AddSlice("Spam", sms.Spam.Count, Colors[1], new TextualSmsHover(sms, Colors[0], Colors[1], true));
            }
            else
            {
                foreach (var (name, count) in distribution.Categories)
                    AddSlice(name, count, Colors[series.Points.Count % Colors.Length], null);
            }

            chart.Series.Add(series);
            chart.Invalidate();

            // only the slice opens the comparison, the legend is a static label
            void AddSlice(string name, int count, Color color, TextualSmsHover? target)
            {
                double share = (double)count / distribution.Total;
                string unit = count == 1 ? "message" : "messages";
                string tooltip = $"{name}\n{count:N0} {unit} ({share:P2})";
                string label = name.Length > 16 ? name[..15] + "…" : name;

                series.Points.Add(new DataPoint(series.Points.Count + 1, count)
                {
                    Color = color,
                    Tag = target,
                    ToolTip = tooltip
                });

                legend.CustomItems.Add(new LegendItem
                {
                    Name = $"{label} ({count:N0})",
                    Color = color,
                    ImageStyle = LegendImageStyle.Rectangle
                });
            }
        }
    }

    /// <summary>
    /// identifies the slice selected for the SMS comparison
    /// </summary>
    public sealed record TextualSmsHover(TextualSmsStatistics Distribution, Color HamColor, Color SpamColor, bool IsSpam);
}
