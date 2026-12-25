namespace ML.WinForms.Presentation.HoverCards
{
    /// <summary>
    /// draws one value column per displayed class
    /// </summary>
    internal sealed class DataSetComparisonCard : HoverCard
    {
        private readonly int _padding;
        private readonly InterfaceFonts _fonts;

        private DataSetComparison Content { get; }
        private DataSetComparisonCardLayout Layout { get; }

        public DataSetComparisonCard(DataSetComparison content, InterfaceFonts fonts, Graphics graphics, int dpi, Size size)
            : base(dpi, size)
        {
            _fonts = fonts;
            Content = content;
            _padding = size.Width < Px(360) ? Px(4) : Px(8);
            int noticeHeight = content.Notice.Length == 0 ? 0 :
                TextRenderer.MeasureText(graphics, content.Notice, fonts.Notice,
                    new Size(size.Width - 2 * _padding, int.MaxValue), Wrap).Height;
            Layout = new DataSetComparisonCardLayout(dpi, content.Rows.Count, content.Columns.Count, size, noticeHeight);
        }

        /// <summary>
        /// draws the selected measure first in regular type
        /// </summary>
        protected override void DrawContent(Graphics g, bool highContrast)
        {
            var navy = highContrast ? SystemColors.Highlight : InterfaceTheme.Heading;
            var white = highContrast ? SystemColors.HighlightText : Color.White;
            var tableInk = highContrast ? SystemColors.WindowText : InterfaceTheme.Accent;
            var accent = highContrast ? SystemColors.WindowText : InterfaceTheme.Heading;
            var rule = highContrast ? SystemColors.WindowText : InterfaceTheme.Line;

            int width = Size.Width;
            int pad = _padding;
            int column = Layout.ColumnWidth;
            int height = Layout.TitleHeight;
            bool paired = Content.Columns.Count == 2;
            bool compact = paired && width < Px(340);
            int side = Px(compact ? 8 : 10);
            int gap = Px(compact ? 2 : 4);
            var headingFont = compact ? _fonts.PreviewHeader : _fonts.SmallBold;
            var labelFont = width < Px(380) ? _fonts.Notice : _fonts.Small;
            int footerGap = Px(compact ? 8 : 16);

            // SMS values align with the color square. Numeric values align with their class names.
            int first;
            int second = width;
            if (paired)
            {
                int valueWidth = compact ? Px(54) : Math.Clamp(column / 2, Px(62), Px(104));
                second = width - pad - valueWidth;
                first = second - column;
                if (Content.MaximumColumn == 0)
                {
                    int labelWidth = TextRenderer.MeasureText(g, Content.FooterLabel, labelFont,
                        Size.Empty, LineFlags & ~TextFormatFlags.EndEllipsis).Width;
                    first = Math.Max(first, pad + labelWidth + footerGap);
                }
            }
            else
            {
                first = width * 56 / 100 - side - gap;
            }

            Fill(g, navy, 0, 0, width, height);
            Text(g, Content.Title, _fonts.SmallBold, white, pad, 0, width - 2 * pad, height);

            int y = height;
            height = Layout.HeadingHeight;
            for (int i = 0; i < Content.Columns.Count; i++)
            {
                int start = i == 0 ? first : second;
                if (!paired)
                    start += side + gap;
                int end = i == 0 && paired ? second - side - 2 * gap : width - pad;
                int swatchX = start - gap - side;
                Fill(g, Content.Columns[i].Color, swatchX, y + (height - side) / 2, side, side);
                Text(g, Content.Columns[i].Name, headingFont, accent, start, y, end - start, height);
            }
            y += height;

            // An extra row appears when an SMS file contains blank messages.
            bool smallRows = compact || Content.Rows.Count > 7;
            var rowFont = smallRows ? _fonts.Notice : _fonts.Small;
            var valueFont = smallRows ? _fonts.PreviewHeader : _fonts.SmallBold;
            for (int i = 0; i < Content.Rows.Count; i++)
            {
                var row = Content.Rows[i];
                height = Layout.RowHeight(i);
                if (i > 0)
                    Fill(g, rule, pad, y, width - pad * 2, 1);

                var ink = row.IsOmission && !highContrast ? InterfaceTheme.Danger : tableInk;
                Text(g, row.Label, rowFont, ink, pad, y, first - 2 * pad, height);
                Text(g, row.Values[0], valueFont, ink, first, y, second - pad - first, height);
                if (paired)
                    Text(g, row.Values[1], valueFont, ink, second, y, width - pad - second, height);
                y += height;
            }

            if (paired)
            {
                // Both classes share this scale, separate from the per-class rows.
                if (!highContrast)
                    Fill(g, InterfaceTheme.Soft, 0, y, width, Layout.FooterHeight + Layout.NoticeHeight);
                Fill(g, rule, 0, y, width, 1);
                int valueLeft = Content.MaximumColumn == 1 ? second : first;
                Text(g, Content.FooterLabel, labelFont, tableInk, pad, y, valueLeft - pad - footerGap, Layout.FooterHeight);
                Text(g, Content.FooterValue, _fonts.SmallBold, tableInk, valueLeft, y, width - pad - valueLeft, Layout.FooterHeight);
                y += Layout.FooterHeight;
            }

            if (Layout.NoticeHeight > 0)
            {
                var bounds = new Rectangle(pad, y, width - 2 * pad, Layout.NoticeHeight);
                TextRenderer.DrawText(g, Content.Notice, _fonts.Notice, bounds,
                    paired || highContrast ? tableInk : InterfaceTheme.Danger, Wrap);
            }
        }
    }

    /// <summary>
    /// sizes the columns and rows for numeric and SMS comparisons
    /// </summary>
    internal sealed class DataSetComparisonCardLayout
    {
        private readonly int _bodyHeight;
        private readonly int _rows;

        public int TitleHeight { get; }
        public int HeadingHeight { get; }
        public int FooterHeight { get; }
        public int NoticeHeight { get; }
        public int ColumnWidth { get; }

        // Distribute rounding pixels across the table instead of adding them to the first row.
        public int RowHeight(int index) => (index + 1) * _bodyHeight / _rows - index * _bodyHeight / _rows;

        public DataSetComparisonCardLayout(int dpi, int rows, int valueColumns, Size size, int noticeHeight)
        {
            int Px(int units) => (int)Math.Round(units * dpi / 96d);
            TitleHeight = Px(30);
            HeadingHeight = Px(26);
            FooterHeight = valueColumns == 2 ? Px(20) : 0;
            ColumnWidth = size.Width / (1 + valueColumns);
            NoticeHeight = noticeHeight > 0 ? Math.Max(Px(22), noticeHeight + Px(4)) : 0;
            _bodyHeight = size.Height - TitleHeight - HeadingHeight - FooterHeight - NoticeHeight;
            _rows = rows;
        }

        internal static Size MinimumForDpi(int dpi) =>
            new((int)Math.Round(312 * dpi / 96d), (int)Math.Round(198 * dpi / 96d));

        /// <summary>
        /// aligns the bottom with the x-axis or centers the card vertically when there are no axes
        /// </summary>
        internal static Rectangle InsideChart(Size minimum, Rectangle area, Rectangle chart, Rectangle plot)
        {
            var visible = Rectangle.Intersect(area, chart);
            if (minimum.Width > visible.Width || minimum.Height > visible.Height)
                return Rectangle.Empty;

            var target = Rectangle.Intersect(visible, plot);
            int top = target.Width > 0 && target.Height > 0
                ? target.Bottom - minimum.Height
                : visible.Top + (visible.Height - minimum.Height) / 2;

            return new Rectangle(
                visible.Left,
                Math.Clamp(top, visible.Top, visible.Bottom - minimum.Height),
                visible.Width, minimum.Height);
        }

        internal static Rectangle AboveChart(Size minimum, int clearance, Rectangle area, Rectangle chart)
        {
            if (minimum.Width > area.Width || minimum.Height > area.Height)
                return Rectangle.Empty;

            // keep the card visible when the preview scrolls partly off screen
            int width = Math.Clamp(chart.Width, minimum.Width, area.Width);
            int y = chart.Top - clearance - minimum.Height;
            return new Rectangle(
                Math.Clamp(chart.Left, area.Left, area.Right - width),
                Math.Clamp(y, area.Top, area.Bottom - minimum.Height),
                width, minimum.Height);
        }
    }
}
