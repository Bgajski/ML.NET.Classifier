using System.Windows.Forms.DataVisualization.Charting;

namespace ML.Visualization
{
    /// <summary>
    /// sets common colors, fonts and margins for dataset and evaluation charts
    /// </summary>
    public static class ChartStyle
    {
        public static void Clear(Chart chart)
        {
            ArgumentNullException.ThrowIfNull(chart);
            chart.Annotations.Clear();
            chart.Series.Clear();
            chart.Titles.Clear();
            chart.Legends.Clear();
            chart.ChartAreas.Clear();
        }

        public static ChartArea Prepare(Chart chart, string xTitle = "", string yTitle = "")
        {
            Clear(chart);
            chart.BackColor = Color.White;
            chart.TextAntiAliasingQuality = TextAntiAliasingQuality.High;

            var area = new ChartArea { BackColor = Color.White };
            chart.ChartAreas.Add(area);
            area.AxisX.Title = xTitle;
            if (yTitle.Length > 0)
            {
                // align the heading with the y-axis labels at the left chart margin
                chart.Titles.Add(new Title(yTitle)
                {
                    Docking = Docking.Top,
                    Alignment = ContentAlignment.MiddleLeft,
                    ForeColor = ChartPalette.Ink
                });
            }

            foreach (var axis in new[] { area.AxisX, area.AxisY })
            {
                axis.LineColor = ChartPalette.Ink;
                axis.MajorTickMark.LineColor = ChartPalette.Ink;
                axis.MajorGrid.LineColor = ChartPalette.Grid;
                axis.IsLabelAutoFit = false;
                axis.LabelStyle.ForeColor = ChartPalette.Ink;
                axis.TitleForeColor = ChartPalette.Ink;
            }

            chart.Legends.Add(new Legend
            {
                Docking = Docking.Bottom,
                Alignment = StringAlignment.Center,
                IsTextAutoFit = false,
                ForeColor = ChartPalette.Ink,
                BackColor = Color.Transparent
            });
            return area;
        }

        /// <summary>
        /// keeps the axis line and one label per category without ticks beside the text
        /// </summary>
        public static void UseCategories(Axis axis)
        {
            axis.Interval = 1;
            axis.MajorGrid.Enabled = false;
            axis.MajorTickMark.Enabled = false;
            axis.MinorTickMark.Enabled = false;
        }
    }

    /// <summary>
    /// keeps chart colors consistent with the metric tables and hover cards
    /// </summary>
    public static class ChartPalette
    {
        public static readonly Color Ink = Color.FromArgb(13, 35, 56);
        internal static readonly Color Grid = Color.FromArgb(195, 209, 222);

        public static readonly Color PositivePrecision = Color.FromArgb(0, 88, 62);
        public static readonly Color PositiveRecall = Color.FromArgb(27, 132, 118);
        public static readonly Color NegativePrecision = Color.FromArgb(137, 31, 48);
        public static readonly Color NegativeRecall = Color.FromArgb(207, 82, 92);

        // use the class color for precision and a lighter shade for recall
        public static readonly Color Ham = Color.FromArgb(14, 73, 135);
        public static readonly Color HamRecall = Color.FromArgb(67, 127, 183);
        public static readonly Color Spam = NegativePrecision;
        public static readonly Color SpamRecall = NegativeRecall;

        internal static readonly Color Curve = Color.FromArgb(9, 91, 155);
        internal static readonly Color Marker = Color.FromArgb(189, 41, 57);
        internal static readonly Color SelectedMarker = Color.FromArgb(163, 25, 48);
        internal static readonly Color Baseline = Color.FromArgb(22, 101, 56);
        internal static readonly Color GainsBaseline = Color.FromArgb(82, 101, 121);
    }
}
