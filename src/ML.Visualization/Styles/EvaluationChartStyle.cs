using System.Windows.Forms.DataVisualization.Charting;

namespace ML.Visualization
{
    /// <summary>
    /// sets the colors and percentage scales for evaluation charts
    /// </summary>
    internal static class EvaluationChartStyle
    {
        internal static ChartArea Prepare(Chart chart, string xTitle, string yTitle)
        {
            ArgumentNullException.ThrowIfNull(chart);
            SharedClassConfusionMatrixChart.Detach(chart);
            return ChartStyle.Prepare(chart, xTitle, yTitle);
        }

        /// <summary>
        /// keeps the same axes and single-row legend layout for ROC, PR and cumulative gains
        /// </summary>
        internal static void PrepareCurveWithPoints(Chart chart, string xTitle, string yTitle)
        {
            var area = Prepare(chart, xTitle, yTitle);
            UsePercentages(area.AxisX);
            UsePercentages(area.AxisY);

            var legend = chart.Legends[0];
            legend.LegendStyle = LegendStyle.Row;
            legend.TextWrapThreshold = 0;
            legend.CellColumns.Add(new LegendCellColumn
            {
                ColumnType = LegendCellColumnType.SeriesSymbol,
                SeriesSymbolSize = new Size(140, 70),
                Margins = new(0, 0, 0, 15)
            });
            legend.CellColumns.Add(new LegendCellColumn
            {
                ColumnType = LegendCellColumnType.Text,
                Text = "#LEGENDTEXT",
                Margins = new(0, 0, 0, 0)
            });
        }

        internal static Series Line(string name, Color color) =>
            new(name)
            {
                ChartType = SeriesChartType.Line,
                Color = color,
                BorderWidth = 2,
                BorderDashStyle = ChartDashStyle.Solid,
                XValueType = ChartValueType.Double,
                YValueType = ChartValueType.Double
            };

        // A random ranking follows the diagonal in ROC and gains, and the class share in PR.
        internal static Series Baseline(string name, Color color, double start, double end)
        {
            var line = Line(name, color);
            line.BorderDashStyle = ChartDashStyle.Dash;
            line.Points.AddXY(0d, start);
            line.Points.AddXY(1d, end);
            return line;
        }

        internal static Series Markers(string name) =>
            new(name)
            {
                ChartType = SeriesChartType.Point,
                Color = ChartPalette.Marker,
                MarkerStyle = MarkerStyle.Circle,
                MarkerSize = 5,
                XValueType = ChartValueType.Double,
                YValueType = ChartValueType.Double
            };

        // space markers by their coordinates to avoid overlap near full recall
        // keep every score group on the curve
        internal static IEnumerable<T> SampleMarkers<T>(
            IEnumerable<T> points, Func<T, (double X, double Y)> position,
            (double X, double Y)? selected = null)
        {
            const int limit = 25;
            const double horizontalGap = 0.06;
            const double verticalGap = 0.12;
            var occupied = new List<(double X, double Y)>();
            if (selected is { } result)
                occupied.Add(result);

            var markers = new List<T>();
            foreach (var point in points)
            {
                var (x, y) = position(point);
                if (occupied.Any(p => Math.Abs(p.X - x) < horizontalGap && Math.Abs(p.Y - y) < verticalGap))
                    continue;

                markers.Add(point);
                occupied.Add((x, y));
            }

            int count = Math.Min(markers.Count, limit);
            for (int i = 0; i < count; i++)
                yield return markers[count <= 1 ? i : i * (markers.Count - 1) / (count - 1)];
        }

        internal static void Highlight(DataPoint marker)
        {
            marker.MarkerStyle = MarkerStyle.Circle;
            marker.MarkerSize = 7;
            marker.MarkerColor = ChartPalette.SelectedMarker;
            marker.MarkerBorderColor = Color.White;
            marker.MarkerBorderWidth = 1;
        }

        internal static void UsePercentages(Axis axis)
        {
            axis.Minimum = 0;
            axis.Maximum = 1;
            axis.Interval = 0.2;
            axis.LabelStyle.Format = "P0";
        }
    }
}
