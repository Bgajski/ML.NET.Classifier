using System.Drawing.Drawing2D;
using System.Windows.Forms.DataVisualization.Charting;

namespace ML.Visualization
{
    /// <summary>
    /// offsets the preview plot while keeping the caption and legend at their original centers
    /// </summary>
    internal sealed class DataSetChartLayout
    {
        // chart positions use percentages of the full chart, including the margins
        private const float LeftShift = 1f;
        private RectangleF _originalPlot;
        private float? _captionCenter;
        private GraphicsState? _legendState;

        internal static void Attach(Chart chart, ChartArea area)
        {
            var layout = new DataSetChartLayout();
            area.Tag = layout;
            if (area.AxisX.Title.Length > 0)
            {
                // let the axis reserve its usual title space, then paint the title at the old center
                area.AxisX.TitleForeColor = Color.Transparent;
                chart.Legends[0].Tag = layout;
            }

            chart.PrePaint -= BeginElement;
            chart.PostPaint -= FinishElement;
            chart.PrePaint += BeginElement;
            chart.PostPaint += FinishElement;
        }

        private static void BeginElement(object? sender, ChartPaintEventArgs e)
        {
            if (e.ChartElement is ChartArea { Tag: DataSetChartLayout layout })
            {
                // move the plot before the chart calculates tick, bar and slice hit regions
                var plot = layout._originalPlot = e.Position.ToRectangleF();
                plot.X = Math.Max(0, plot.X - LeftShift);
                e.Position.FromRectangleF(plot);
                return;
            }

            if (e.ChartElement is not Legend { Tag: DataSetChartLayout legend } ||
                legend._captionCenter is not float center)
                return;

            var bounds = e.ChartGraphics.GetAbsoluteRectangle(e.Position.ToRectangleF());
            float width = e.ChartGraphics.GetAbsoluteRectangle(new RectangleF(0, 0, 100, 100)).Width;
            if (bounds.Width <= 0 || bounds.Width >= width)
                return;

            // limit the shift for long class names on narrow displays
            float left = Math.Clamp(center - bounds.Width / 2, 0, width - bounds.Width);
            var graphics = e.ChartGraphics.Graphics;
            legend._legendState = graphics.Save();
            graphics.TranslateTransform(left - bounds.Left, 0);
        }

        private static void FinishElement(object? sender, ChartPaintEventArgs e)
        {
            if (e.ChartElement is ChartArea { Tag: DataSetChartLayout layout } area)
            {
                // restore the automatic bounds so repeated paints never accumulate offsets
                e.Position.FromRectangleF(layout._originalPlot);
                if (area.AxisX.Title.Length == 0)
                    return;

                var plot = layout._originalPlot;
                // the chart leaves one percent below the bottom axis title
                var anchor = e.ChartGraphics.GetAbsolutePoint(
                    new PointF(plot.Left + plot.Width / 2, area.Position.ToRectangleF().Bottom - 1f));
                layout._captionCenter = anchor.X;
                using var brush = new SolidBrush(ChartPalette.Ink);
                using var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Far };
                e.ChartGraphics.Graphics.DrawString(area.AxisX.Title, area.AxisX.TitleFont, brush, anchor, format);
            }
            else if (e.ChartElement is Legend { Tag: DataSetChartLayout legend } && legend._legendState != null)
            {
                e.ChartGraphics.Graphics.Restore(legend._legendState);
                legend._legendState = null;
            }
        }
    }
}
