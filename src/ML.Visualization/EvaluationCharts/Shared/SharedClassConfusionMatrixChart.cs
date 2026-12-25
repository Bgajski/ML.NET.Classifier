using System.Windows.Forms.DataVisualization.Charting;
using ML.Models;

namespace ML.Visualization
{
    /// <summary>
    /// displays actual classes in rows and predicted classes in columns
    /// </summary>
    public static class SharedClassConfusionMatrixChart
    {
        // use the same chart percentages for the cells, labels and hover areas
        private const float Gap = 1;
        private static readonly string[] CellCodes = ["TN", "FP", "FN", "TP"];
        private const float Left = 22;
        private const float Right = 97;
        private const float Top = 20;
        private const float Bottom = 88;
        private const float CellWidth = (Right - Left - Gap) / 2;
        private const float CellHeight = (Bottom - Top - Gap) / 2;

        private sealed record Matrix(string First, string Second, SharedClassConfusionMatrix Counts, bool IsSms);

        // the second class is the target for both numeric and text results
        public static void Show(SharedClassConfusionMatrix counts, Chart chart, string first, string second, bool isSms)
        {
            var matrix = new Matrix(first, second, counts, isSms);
            var area = EvaluationChartStyle.Prepare(chart, "", "");
            area.Visible = false;
            // use the axis label style to hide row percentages during a dataset comparison
            area.AxisY.LabelStyle.Format = "P2";
            chart.Legends[0].Enabled = false;
            var series = new Series("Confusion matrix") { Enabled = false, Tag = matrix };
            chart.Series.Add(series);

            // store cells in reading order, with actual classes in rows
            AddCell(0, 0, counts.TrueNegatives, matrix.IsSms ? "Ham accepted" : "True negative",
                ChartPalette.PositivePrecision, Color.FromArgb(193, 231, 213));
            AddCell(0, 1, counts.FalsePositives, matrix.IsSms ? "False alarm" : "False positive",
                ChartPalette.NegativeRecall, Color.FromArgb(252, 233, 235));
            AddCell(1, 0, counts.FalseNegatives, matrix.IsSms ? "Missed spam" : "False negative",
                ChartPalette.NegativePrecision, Color.FromArgb(245, 196, 201));
            AddCell(1, 1, counts.TruePositives, matrix.IsSms ? "Spam caught" : "True positive",
                ChartPalette.PositiveRecall, Color.FromArgb(231, 247, 237));
            chart.PostPaint += Draw;
            chart.Invalidate();

            void AddCell(int row, int column, int value, string caption, Color accent, Color background)
            {
                string actual = row == 0 ? matrix.First : matrix.Second;
                string predicted = column == 0 ? matrix.First : matrix.Second;
                int total = row == 0 ? counts.ActualNegatives : counts.ActualPositives;
                string rate = total > 0 ? ((double)value / total).ToString(area.AxisY.LabelStyle.Format) : "-";
                caption += $" ({CellCodes[row * 2 + column]})";
                string tooltip = $"{caption}\nActual  {actual}\nPredicted  {predicted}\n{value:N0} of {total:N0}  ({rate})";
                var point = new DataPoint(series.Points.Count + 1, value)
                {
                    Color = accent,
                    LabelBackColor = background,
                    LabelForeColor = row == column ? ChartPalette.PositivePrecision : ChartPalette.NegativePrecision,
                    Label = caption,
                    AxisLabel = rate,
                    ToolTip = tooltip
                };
                series.Points.Add(point);

                // make the entire cell selectable even when the count is zero
                chart.Annotations.Add(new RectangleAnnotation
                {
                    X = Left + (CellWidth + Gap) * column,
                    Y = Top + (CellHeight + Gap) * row,
                    Width = CellWidth,
                    Height = CellHeight,
                    BackColor = Color.Transparent,
                    LineColor = Color.Transparent,
                    ToolTip = tooltip
                });
            }
        }

        internal static void Detach(Chart chart) => chart.PostPaint -= Draw;

        // draw on the chart surface so PNG exports include the matrix
        private static void Draw(object? sender, ChartPaintEventArgs e)
        {
            if (e.ChartElement is not Chart chart || chart.Series.Count != 1 ||
                chart.Series[0].Tag is not Matrix matrix || chart.Annotations.Count != 4)
                return;

            var canvas = e.ChartGraphics;
            var graphics = canvas.Graphics;
            var points = chart.Series[0].Points;
            var heading = chart.ChartAreas[0].AxisX.TitleFont;
            using var number = ChartFonts.CreateCountFont(chart.Font);
            using var format = new StringFormat(StringFormatFlags.NoWrap)
            {
                Alignment = StringAlignment.Center,
                LineAlignment = StringAlignment.Center,
                Trimming = StringTrimming.EllipsisCharacter
            };

            var firstInk = matrix.IsSms ? ChartPalette.Ham : ChartPalette.Ink;
            var secondInk = matrix.IsSms ? ChartPalette.Spam : ChartPalette.Ink;
            var counts = matrix.Counts;
            float headerY = Top * 0.75f;
            Label("Predicted", (Left + Right) / 2, Top / 4, Right - Left, heading, ChartPalette.Ink);
            Label("Actual", Left / 2, headerY, Left - Gap, heading, ChartPalette.Ink);
            ClassLabels(matrix.First, firstInk, 0, counts.ActualNegatives);
            ClassLabels(matrix.Second, secondInk, 1, counts.ActualPositives);

            void ClassLabels(string name, Color ink, int index, int rowTotal)
            {
                float columnX = Left + CellWidth / 2 + index * (CellWidth + Gap);
                float rowY = Top + CellHeight / 2 + index * (CellHeight + Gap);
                Label(name, columnX, headerY, CellWidth, heading, ink);
                Label(name, Left / 2, rowY - 5, Left - Gap, heading, ink);
                string totalLabel = $"{rowTotal:N0} total";
                if (graphics.MeasureString(totalLabel, chart.Font).Width > canvas.GetAbsoluteSize(new SizeF(Left - Gap, 0)).Width)
                    totalLabel = rowTotal.ToString("N0");
                Label(totalLabel, Left / 2, rowY + 5, Left - Gap, chart.Font, ChartPalette.Ink);
            }

            // keep each percentage tied to its actual row, including on narrow charts
            float cellPixels = canvas.GetAbsoluteSize(new SizeF(CellWidth, CellHeight)).Width;
            bool shortCaptions = points.Any(p => graphics.MeasureString(p.Label, heading).Width > cellPixels);
            bool shortRates = points.Any(p => graphics.MeasureString($"{p.AxisLabel} of row", chart.Font).Width > cellPixels);
            for (int i = 0; i < points.Count; i++)
            {
                var point = points[i];
                var region = chart.Annotations[i];
                var box = new RectangleF((float)region.X, (float)region.Y, (float)region.Width, (float)region.Height);
                var pixels = canvas.GetAbsoluteRectangle(box);
                using var background = new SolidBrush(point.LabelBackColor);
                using var accent = new SolidBrush(point.Color);
                graphics.FillRectangle(background, pixels);
                graphics.FillRectangle(accent, pixels.X, pixels.Y, pixels.Width, pixels.Height * 0.04f);

                float x = box.Left + box.Width / 2;
                string count = point.YValues[0].ToString("N0");
                var countFont = pixels.Height < 4.5f * chart.Font.GetHeight(graphics) ||
                    graphics.MeasureString(count, number).Width > pixels.Width ? heading : number;
                string rate = shortRates || point.AxisLabel == "-" ? point.AxisLabel : $"{point.AxisLabel} of row";
                // preserve the cell identifier at narrow widths instead of clipping the suffix
                string caption = shortCaptions ? CellCodes[i] : point.Label;
                Label(caption, x, box.Top + box.Height * 0.21f, box.Width, heading, ChartPalette.Ink);
                Label(count, x, box.Top + box.Height * 0.51f, box.Width, countFont, point.LabelForeColor);
                Label(rate, x, box.Top + box.Height * 0.81f, box.Width, chart.Font,
                    chart.ChartAreas[0].AxisY.LabelStyle.ForeColor);
            }

            int total = counts.Total;
            int correct = counts.Correct;
            string summary = total > 0
                ? $"{correct:N0} of {total:N0} correct ({counts.Accuracy:P2})"
                : "No test records";
            Label(summary, 50, (Bottom + 100) / 2, 96, heading, ChartPalette.Ink);

            void Label(string text, float x, float y, float width, Font font, Color ink)
            {
                var bounds = canvas.GetAbsoluteRectangle(new RectangleF(x - width / 2, y - 5, width, 10));
                float line = font.GetHeight(graphics) * 1.2f;
                bounds.Y += (bounds.Height - line) / 2;
                bounds.Height = line;
                using var brush = new SolidBrush(ink);
                graphics.DrawString(text, font, brush, bounds, format);
            }
        }
    }
}
