using ML.WinForms.Presentation.HoverCards;

namespace ML.WinForms.Presentation
{
    /// <summary>
    /// displays model descriptions and chart explanations with selectable text
    /// </summary>
    internal sealed class ExplanationView : RichTextBox
    {
        private Font? _spacing;
        private Font? _body;
        private Font? _bodyBold;
        private bool _updating;

        private Explanation? _current;
        private ModelSummaryLayout? _modelLayout;
        private readonly List<int> _paragraphStarts = [];

        internal InterfaceIcons? Icons { get; set; }
        private IReadOnlyList<IconId> ParagraphIcons { get; set; } = [];
        private IReadOnlyList<PerformanceHover> _guideCards = [];

        private int TextInset => LogicalToDeviceUnits(8) + IconIndent;
        private int IconIndent => Icons != null && ParagraphIcons.Count > 0 ? LogicalToDeviceUnits(23) : 0;

        public ExplanationView()
        {
            ReadOnly = true;
            BorderStyle = BorderStyle.FixedSingle;
            BackColor = InterfaceTheme.Paper;
            ForeColor = InterfaceTheme.Ink;
            WordWrap = true;
            DetectUrls = false;
            ScrollBars = RichTextBoxScrollBars.Vertical;
        }

        internal void ConfigureText(InterfaceFonts fonts)
        {
            Font = _body = fonts.Body;
            _spacing = fonts.ParagraphGap;
            _bodyBold = fonts.BodyBold;
        }

        internal void ClearExplanation()
        {
            _paragraphStarts.Clear();
            ParagraphIcons = [];
            _current = null;
            _modelLayout = null;
            _guideCards = [];
            Clear();
            Invalidate();
        }

        internal void Present(Explanation copy, IReadOnlyList<IconId> icons,
            IReadOnlyList<PerformanceHover>? guideCards = null, bool showGuide = false)
        {
            ParagraphIcons = icons;
            _guideCards = guideCards ?? [];
            _current = copy;
            _modelLayout = copy.ModelRows.Count > 0 ? ModelSummaryLayout.Create(copy) : null;
            FormatSummary(showGuide);
        }

        /// <summary>
        /// formats the selected model guide or the chart paragraphs
        /// </summary>
        private void FormatSummary(bool showGuide = false)
        {
            if (_updating || IsDisposed || Disposing || _current is not { } copy)
                return;

            // avoid another layout pass when formatting changes the scrollbar
            _updating = true;
            try
            {
                // keep the font size fixed when the text wraps after resizing
                Font body = _body ?? Font;
                if (_modelLayout is { } layout)
                {
                    WriteModel(layout, body);
                    if (showGuide && layout.HeadingStart >= 0)
                    {
                        // reveal the selected guide in short windows without moving keyboard focus
                        Select(TextLength, 0);
                        ScrollToCaret();
                        Select(layout.HeadingStart, 0);
                        ScrollToCaret();
                        return;
                    }
                }
                else
                {
                    _paragraphStarts.Clear();
                    Clear();
                    foreach (var row in copy.ChartRows)
                        Paragraph(row.InlineText, body, ForeColor, row.Title.Length);
                }
                StartAtTop();
            }
            finally
            {
                _updating = false;
                Invalidate();
            }
        }

        // RichEdit paints the text itself. Use its live character positions to keep
        // the icons aligned after wrapping or scrolling, without changing copied text
        private Rectangle IconBounds(int start)
        {
            var position = GetPositionFromCharIndex(start);
            int side = Math.Min(LogicalToDeviceUnits(18), position.X - LogicalToDeviceUnits(4));
            if (side <= 0)
                return Rectangle.Empty;

            int line = (int)Math.Ceiling((_bodyBold ?? Font).GetHeight(DeviceDpi) * ZoomFactor);
            return new Rectangle(Math.Max(0, position.X - IconIndent), position.Y + (line - side) / 2, side, side);
        }

        protected override void WndProc(ref Message m)
        {
            const int WmPaint = 0x000F;
            const int WmPrintClient = 0x0318;
            base.WndProc(ref m);
            if (m.Msg is not (WmPaint or WmPrintClient) || _updating || !IsHandleCreated ||
                IsDisposed || Disposing || Icons == null || IconIndent == 0)
                return;

            using var graphics = m.Msg == WmPrintClient && m.WParam != 0
                ? Graphics.FromHdc(m.WParam) : CreateGraphics();
            using var background = new SolidBrush(BackColor);
            for (int i = 0; i < Math.Min(ParagraphIcons.Count, _paragraphStarts.Count); i++)
            {
                int start = _paragraphStarts[i];
                var bounds = IconBounds(start);
                if (!bounds.IntersectsWith(ClientRectangle))
                    continue;

                var color = start == _modelLayout?.HeadingStart ? InterfaceTheme.Red : InterfaceTheme.Heading;
                var icon = Icons.Get(ParagraphIcons[i], bounds.Width, tint: color);
                graphics.FillRectangle(background, bounds);
                graphics.DrawImageUnscaled(icon, bounds.Location);
            }
        }

        protected override void OnVScroll(EventArgs e)
        {
            base.OnVScroll(e);
            if (!_updating && IconIndent > 0)
                Invalidate(new Rectangle(0, 0, TextInset, ClientSize.Height));
        }

        internal PerformanceHover? GuideAt(Point location)
        {
            // first card describes the heading. The remaining cards follow the labels
            if (_guideCards.Count == 0 || ResultLabelIndexAt(location) is not int index)
                return null;
            return index < _guideCards.Count ? _guideCards[index] : null;
        }

        private int? ResultLabelIndexAt(Point location)
        {
            if (_modelLayout is not { HeadingStart: >= 0 } layout)
                return null;

            bool inMargin = IconIndent > 0 && location.X < TextInset;
            int index = inMargin ? -1 : GetCharIndexFromPosition(location);
            int resultIndex = 0; // heading comes first, followed by its definitions
            for (int i = 0; i < layout.Labels.Count; i++)
            {
                var (start, length) = layout.Labels[i];
                if (start < layout.HeadingStart)
                    continue;
                if ((index >= start && index < start + length) ||
                    (inMargin && i < ParagraphIcons.Count && IconBounds(start).Contains(location)))
                    return resultIndex;
                resultIndex++;
            }
            return null;
        }

        private void WriteModel(ModelSummaryLayout layout, Font body)
        {
            _paragraphStarts.Clear();
            Text = layout.Text;
            SelectAll();
            SelectionFont = body;
            SelectionColor = ForeColor;
            IndentParagraphs();

            foreach (var (start, length) in layout.Labels)
            {
                _paragraphStarts.Add(start);
                if (start > 0)
                {
                    // match the paragraph spacing used in chart explanations
                    Select(start - 1, 1);
                    SelectionFont = _spacing ?? body;
                }

                Select(start, length);
                SelectionFont = _bodyBold ?? body;
                SelectionColor = start == layout.HeadingStart ? InterfaceTheme.Red : InterfaceTheme.Heading;
            }
        }

        private void IndentParagraphs()
        {
            SelectionRightIndent = LogicalToDeviceUnits(8);
            SelectionIndent = TextInset;
        }

        private void Paragraph(string text, Font font, Color color, int lead = 0)
        {
            if (TextLength > 0)
                Write("\n", font, color);

            Write("\n", _spacing ?? font, color);
            Select(TextLength, 0);
            _paragraphStarts.Add(TextLength);
            IndentParagraphs();
            if (lead > 0)
                Write(text[..lead], _bodyBold ?? font, InterfaceTheme.Heading);

            Write(text[lead..], font, color);
        }

        private void Write(string text, Font font, Color color)
        {
            Select(TextLength, 0);
            SelectionFont = font;
            SelectionColor = color;
            SelectedText = text;
        }

        private void StartAtTop()
        {
            Select(0, 0);
            ScrollToCaret();
        }

        protected override void OnDpiChangedAfterParent(EventArgs e)
        {
            base.OnDpiChangedAfterParent(e);
            FormatSummary();
        }
    }
}
