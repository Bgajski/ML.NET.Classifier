using System.Windows.Forms.DataVisualization.Charting;
using ML.Evaluation;

namespace ML.Visualization
{
    /// <summary>
    /// compares cumulative gains for ham and spam against random selection
    /// </summary>
    public static class TextualSmsGainsChart
    {
        /// <summary>
        /// plots the calculated gains and marks the spam review point
        /// </summary>
        public static (Series Ham, Series Spam, Series Baseline) Show(TextualSmsGainsData data, Chart chart)
        {
            ArgumentNullException.ThrowIfNull(data);
            EvaluationChartStyle.PrepareCurveWithPoints(chart, "Messages inspected", "Target class found");

            var ham = AddCurve(chart, "Ham", data.Ham, ChartPalette.Ham);
            var spam = AddCurve(chart, "Spam", data.Spam, ChartPalette.Spam, data.SpamReview());
            var baseline = EvaluationChartStyle.Baseline("Random selection", ChartPalette.GainsBaseline, 0, 1);
            baseline.ToolTip = "Random selection at the highlighted review size";
            chart.Series.Add(baseline);
            chart.Invalidate();
            return (ham, spam, baseline);
        }

        private static Series AddCurve(
            Chart chart,
            string name,
            IReadOnlyList<TextualSmsGainPoint> points,
            Color color,
            TextualSmsGainPoint? highlight = null)
        {
            var series = EvaluationChartStyle.Line(name, color);
            series.ToolTip = name + "\nInspected #VALX{P2}\nFound #VALY{P2}";
            foreach (var point in points)
            {
                int index = series.Points.AddXY(point.Population, point.Gain);
                series.Points[index].Tag = point;
                if (highlight == point)
                    EvaluationChartStyle.Highlight(series.Points[index]);
            }

            chart.Series.Add(series);
            return series;
        }
    }
}
