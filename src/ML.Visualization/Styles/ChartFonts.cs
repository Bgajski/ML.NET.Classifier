using System.Windows.Forms.DataVisualization.Charting;

namespace ML.Visualization
{
    /// <summary>
    /// keeps chart labels, headings and exported captions in the same font family
    /// </summary>
    public sealed class ChartFonts(FontFamily family) : IDisposable
    {
        public const string FamilyName = "IBM Plex Sans";
        private const float LabelSize = 10;

        public Font Label { get; } = new(family, LabelSize);
        public Font Heading { get; } = new(family, LabelSize, FontStyle.Bold);
        private Font SmallLabel { get; } = new(family, 8);
        public Font ExportTitle { get; } = new(family, 13, FontStyle.Bold);

        public static Font CreateCountFont(Font label) =>
            new(label.FontFamily, 16, FontStyle.Bold);

        /// <summary>
        /// sets the fonts after a dataset or evaluation chart rebuilds its elements
        /// </summary>
        public void Apply(Chart chart)
        {
            chart.Font = Label;
            foreach (var area in chart.ChartAreas)
            {
                area.AxisX.LabelStyle.Font = area.AxisY.LabelStyle.Font = Label;
                area.AxisX.TitleFont = area.AxisY.TitleFont = Heading;
            }

            foreach (var series in chart.Series)
                series.Font = Label;
            ApplyLegendFont(chart);
            foreach (var title in chart.Titles)
                title.Font = Heading;
        }

        // a single-row legend drops the last item when there is too little space
        public void ApplyLegendFont(Chart chart)
        {
            foreach (var legend in chart.Legends)
            {
                bool compact = legend.LegendStyle == LegendStyle.Row && chart.ClientSize.Width < chart.LogicalToDeviceUnits(380);
                var font = compact ? SmallLabel : Label;
                if (legend.Font != font)
                    legend.Font = font;
            }
        }

        public void Dispose()
        {
            Label.Dispose();
            Heading.Dispose();
            SmallLabel.Dispose();
            ExportTitle.Dispose();
        }
    }
}
