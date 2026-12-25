namespace ML.WinForms.Presentation.HoverCards
{
    /// <summary>
    /// draws a metric calculation or a note about the dataset chart
    /// </summary>
    internal sealed class MetricCard : HoverCard
    {
        private readonly Font _body;
        private readonly Font _bold;
        private readonly Font _note;
        private readonly int[] _valueWidths;
        private readonly PerformanceHover _target;
        private readonly IconId _icon;
        private readonly InterfaceIcons _icons;
        private readonly int _padding;
        private readonly MetricCardLayout _layout;
        private readonly int _footerHeight;
        private readonly int _footerWidth;

        /// <summary>
        /// keeps the complete interpretation below the calculation
        /// </summary>
        public MetricCard(PerformanceHover target, InterfaceFonts fonts, InterfaceIcons icons,
            Graphics graphics, int dpi, Size panel) : base(dpi, panel)
        {
            _icons = icons;
            _icon = InterfaceIcons.ForMetric(target.Id);
            _padding = Px(8);

            Size Measure(string text, Font font) => TextRenderer.MeasureText(
                graphics, text, font, Size.Empty, BaseFlags | TextFormatFlags.SingleLine);

            int LineHeight(Font body, Font bold) => Math.Max(Measure("Mg", body).Height, Measure("Mg", bold).Height);
            int line = LineHeight(fonts.Small, fonts.SmallBold);
            bool compact = panel.Height < 9 * line + Px(14);
            _bold = compact ? fonts.PreviewHeader : fonts.SmallBold;
            _body = compact ? fonts.Notice : fonts.Small;
            if (compact)
                line = LineHeight(_body, _bold);

            _layout = MetricCardLayout.Create(panel.Height, dpi, line);
            // Preserve the distinction between a ranking score and the model's decision threshold.
            if (target.Rows is [.., { CompactLabel: string scale } cutoff] &&
                (compact || _layout.FiguresHeight(target.Rows.Length) + 4 * line + Px(8) > panel.Height))
            {
                string title = $"PR ({scale} {cutoff.Value})";
                int headingWidth = panel.Width - 3 * _padding - Px(16);
                if (Measure(title, _bold).Width > headingWidth)
                    title = $"{char.ToUpperInvariant(scale[0])}{scale[1..]} {cutoff.Value}";

                target = target with { Title = title, Rows = target.Rows[..^1] };
            }

            _target = target;
            _valueWidths = target.Rows.Select(row => Measure(row.Value, _bold).Width).ToArray();

            _footerWidth = Math.Max(1, panel.Width - 2 * _padding);
            int available = panel.Height - _layout.FiguresHeight(target.Rows.Length);
            int NoteHeight(Font font) => TextRenderer.MeasureText(graphics, target.Explanation, font,
                new Size(_footerWidth, int.MaxValue), Wrap).Height;
            _note = _body;
            int required = NoteHeight(_note);
            if (required > available - 2 && !compact)
            {
                _note = fonts.Notice;
                required = NoteHeight(_note);
            }
            int inset = Math.Clamp((available - required) / 2, 1, Px(6));
            _footerHeight = Math.Max(0, available - 2 * inset);
        }

        protected override void DrawContent(Graphics g, bool contrast)
        {
            var ink = contrast ? SystemColors.WindowText : InterfaceTheme.Ink;
            var navy = contrast ? SystemColors.Highlight : InterfaceTheme.Heading;
            var white = contrast ? SystemColors.HighlightText : Color.White;
            var tableInk = contrast ? ink : InterfaceTheme.Accent;
            var rule = contrast ? ink : InterfaceTheme.Line;
            int cardWidth = Size.Width;

            Fill(g, navy, 0, 0, cardWidth, _layout.Heading);

            int side = Math.Min(Px(16), Math.Min(_layout.Heading - Px(4), cardWidth - 3 * _padding));
            int titleLeft = _padding;
            if (side > 0)
            {
                int iconTop = (_layout.Heading - side) / 2;
                var icon = contrast ? _icons.Get(_icon, side, tint: white) : _icons.Get(_icon, side, onBlue: true);
                g.DrawImageUnscaled(icon, _padding, iconTop);
                titleLeft += _padding + side;
            }
            Text(g, _target.Title, _bold, white, titleLeft, 0,
                Math.Max(1, cardWidth - titleLeft - _padding), _layout.Heading);

            int top = _layout.Heading;
            for (int i = 0; i < _target.Rows.Length; i++)
            {
                var row = _target.Rows[i];
                bool first = i == 0;
                int height = first ? _layout.Primary : _layout.Row;
                if (!first)
                    Fill(g, rule, _padding, top, cardWidth - 2 * _padding, 1);

                // keep long labels out of the value column
                int column = Math.Min(_valueWidths[i] + _padding, cardWidth * 2 / 3);
                Text(g, row.Label, _body, tableInk,
                    _padding, top, Math.Max(1, cardWidth - column - 2 * _padding), height);
                Text(g, row.Value, _bold, tableInk,
                    cardWidth - column, top, Math.Max(1, column - _padding), height, true);
                top += height;
            }

            if (_footerHeight > 0)
            {
                Fill(g, contrast ? SystemColors.Window : InterfaceTheme.Soft, 0, top, cardWidth, Size.Height - top);
                Fill(g, rule, 0, top, cardWidth, 1);
                int footerTop = top + (Size.Height - top - _footerHeight) / 2;
                var footer = new Rectangle(_padding, footerTop, _footerWidth, _footerHeight);
                TextRenderer.DrawText(g, _target.Explanation, _note, footer, ink, Wrap | TextFormatFlags.EndEllipsis);
            }
        }
    }

    /// <summary>
    /// calculates row spacing from the panel height, font and display scale
    /// </summary>
    internal readonly record struct MetricCardLayout(int Heading, int Primary, int Row)
    {
        // A short window can leave less than six lines in the guide. Cover only
        // the adjacent heading strips while the card is visible. The table stays in place.
        internal static Rectangle Bounds(Rectangle guide, int tableTop, int dpi) =>
            guide.Height >= (int)Math.Round(174 * dpi / 96d) ? guide :
                Rectangle.FromLTRB(guide.Left, 0, guide.Right, Math.Max(guide.Bottom, tableTop));

        internal static MetricCardLayout Create(int height, int dpi, int lineHeight)
        {
            int Px(int units) => (int)Math.Round(units * dpi / 96d);

            // Reserve four lines for the interpretation. Use identical spacing
            // across metrics so that moving the pointer cannot move the rows.
            const int rows = 4;
            int minimum = lineHeight + 1;
            int available = height - (4 * lineHeight + Px(8));
            int emphasis = Math.Clamp(available - (rows + 1) * minimum, 0, Px(4));
            int heading = Math.Clamp(available - rows * minimum - emphasis, lineHeight, Math.Max(lineHeight, Px(30)));
            int spacing = Math.Clamp((available - heading - emphasis) / rows, minimum, Math.Max(minimum, Px(42)));
            return new(heading, spacing + emphasis, spacing);
        }

        internal int FiguresHeight(int rows) =>
            rows == 0 ? Heading : Heading + Primary + (rows - 1) * Row;
    }

    /// <summary>
    /// temporarily replaces the chart explanation with the selected metric or point
    /// </summary>
    internal sealed class MetricCardView : Control
    {
        private PerformanceHover? _metric;
        private readonly InterfaceFonts _fonts;
        private readonly InterfaceIcons _icons;
        private MetricCard? _card;

        internal MetricCardView(InterfaceFonts fonts, InterfaceIcons icons)
        {
            _fonts = fonts;
            _icons = icons;
            Name = "metricCardView";
            AccessibleRole = AccessibleRole.ToolTip;
            Visible = false;
            DoubleBuffered = true;
            TabStop = false;
            SetStyle(ControlStyles.Selectable, false);
        }

        internal void Present(PerformanceHover metric)
        {
            _metric = metric;
            _card = null;
            AccessibleName = metric.Title;
            AccessibleDescription = metric.PlainText;
            Show();
            Invalidate();
        }

        internal void Dismiss()
        {
            if (IsDisposed)
                return;

            Hide();
            _metric = null;
            _card = null;
            AccessibleName = AccessibleDescription = null;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (_metric == null || ClientSize.Width <= 0 || ClientSize.Height <= 0)
                return;

            _card ??= new MetricCard(_metric, _fonts, _icons, e.Graphics, DeviceDpi, ClientSize);
            _card.Draw(e.Graphics);
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            _card = null;
            base.OnSizeChanged(e);
            Invalidate();
        }

        protected override void OnDpiChangedAfterParent(EventArgs e)
        {
            _card = null;
            base.OnDpiChangedAfterParent(e);
            Invalidate();
        }
    }
}
