using ML.WinForms.Presentation.HoverCards;

namespace ML.WinForms.Presentation
{
    /// <summary>
    /// displays metric names and values with optional captions across both columns
    /// </summary>
    internal sealed class MetricTable : DataGridView
    {
        private const TextFormatFlags CaptionFlags =
            TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;
        private bool _fitting;
        private bool _keepCaptions;
        private PerformanceHover?[] _hoverCards = [];

        internal event EventHandler? MetricHelpRequested;

        internal InterfaceIcons? Icons { get; set; }
        internal Font? CaptionFont { get; set; }
        internal IReadOnlyList<MetricRow> Metrics { get; private set; } = [];

        public MetricTable()
        {
            DoubleBuffered = true;
            AllowUserToAddRows = AllowUserToDeleteRows = AllowUserToResizeRows = false;
            AllowUserToResizeColumns = false;
            ColumnHeadersVisible = RowHeadersVisible = false;
            AutoGenerateColumns = false;
            BorderStyle = BorderStyle.FixedSingle;
            CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            GridColor = InterfaceTheme.Line;
            BackgroundColor = InterfaceTheme.Paper;
            ScrollBars = ScrollBars.None;
            ReadOnly = true;
            StandardTab = true;
            TabStop = false;
            SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            ClipboardCopyMode = DataGridViewClipboardCopyMode.EnableWithoutHeaderText;
            DefaultCellStyle = new DataGridViewCellStyle
            {
                ForeColor = InterfaceTheme.Ink,
                BackColor = InterfaceTheme.Paper,
                SelectionForeColor = InterfaceTheme.Ink,
                SelectionBackColor = InterfaceTheme.Selected,
                WrapMode = DataGridViewTriState.False
            };
        }

        internal void ClearMetrics()
        {
            Metrics = [];
            TabStop = false;
            AccessibleDescription = string.Empty;

            Rows.Clear();
            _hoverCards = [];
            ScrollBars = ScrollBars.None;
        }

        internal void ShowSummary(ResultPresentation result, Font valueFont)
        {
            if (result.Rows.Count != result.Cards.Length)
                throw new ArgumentException("Each metric requires one hover card.", nameof(result));

            AccessibleName = result.View.Title;
            ShowRows(result.Rows, valueFont, result.View.Id is MetricId.Importance or MetricId.Calibration,
                result.Cards);
        }

        /// <summary>
        /// displays one row per metric in the order supplied by the presenter
        /// </summary>
        internal void ShowRows(IReadOnlyList<MetricRow> items, Font valueFont) =>
            ShowRows(items, valueFont, false, new PerformanceHover?[items.Count]);

        private void ShowRows(IReadOnlyList<MetricRow> items, Font valueFont, bool keepCaptions,
            PerformanceHover?[] cards)
        {
            ClearMetrics();
            _keepCaptions = keepCaptions;
            Columns.Clear();
            Metrics = items;
            _hoverCards = cards;
            if (items.Count > 0)
            {
                AccessibleDescription = "Use the arrow keys to select a metric, Enter or F1 to explain it, " +
                    "and Escape to close the explanation.";
                if (CaptionFont != null)
                    AccessibleDescription += " " + string.Join(" ", items.Select(item => $"{item.Label}. {item.Caption}"));
            }

            AddColumn("Measure", 73, null);
            AddColumn("Value", 27, valueFont);
            foreach (var item in items)
                Rows.Add(item.Label, item.Value);

            TabStop = Rows.Count > 0;
            CurrentCell = Focused && TabStop ? this[0, 0] : null;
            FitRows();
            if (Rows.Count > 0 && FirstDisplayedScrollingRowIndex > 0)
                FirstDisplayedScrollingRowIndex = 0;
        }

        private void AddColumn(string heading, int weight, Font? valueFont)
        {
            var column = new DataGridViewTextBoxColumn
            {
                HeaderText = heading,
                AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
                FillWeight = weight,
                SortMode = DataGridViewColumnSortMode.NotSortable
            };
            if (valueFont != null)
            {
                column.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
                column.DefaultCellStyle.Font = valueFont;
                column.DefaultCellStyle.ForeColor = InterfaceTheme.Heading;
                column.DefaultCellStyle.SelectionForeColor = InterfaceTheme.Heading;
            }
            Columns.Add(column);
        }

        // metric belongs to the entire row
        internal void SetHover(int row, PerformanceHover card) => _hoverCards[row] = card;

        internal PerformanceHover? CurrentHover => CurrentRow is { } row ? CardAt(row.Index) : null;

        private PerformanceHover? CardAt(int index) =>
            index >= 0 && index < _hoverCards.Length ? _hoverCards[index] : null;

        internal PerformanceHover? HoverAt(Point location)
        {
            var hit = HitTest(location.X, location.Y);
            return hit.Type == DataGridViewHitTestType.Cell ? CardAt(hit.RowIndex) : null;
        }

        protected override void OnEnter(EventArgs e)
        {
            base.OnEnter(e);
            // user can scroll the table before focusing it
            if (CurrentCell == null && Rows.Count > 0)
                CurrentCell = this[0, Math.Max(0, FirstDisplayedScrollingRowIndex)];
        }

        /// <summary>
        /// handles keyboard navigation and metric explanations
        /// </summary>
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData is Keys.Enter or Keys.F1 && CurrentHover != null && MetricHelpRequested != null)
            {
                MetricHelpRequested(this, EventArgs.Empty);
                return true;
            }

            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            FitRows();
        }

        protected override void OnDpiChangedAfterParent(EventArgs e)
        {
            base.OnDpiChangedAfterParent(e);
            FitRows();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if (ScrollBars == ScrollBars.Vertical)
                base.OnMouseWheel(e);
        }

        /// <summary>
        /// fits rows to the available height and enables scrolling on overflow
        /// </summary>
        private void FitRows()
        {
            if (_fitting || Rows.Count == 0 || Columns.Count < 2 || IsDisposed || Disposing)
                return;

            _fitting = true;
            try
            {
                // subtract both borders to avoid scrolling an entire row for one extra pixel
                int available = Math.Max(0, ClientSize.Height - 2 * SystemInformation.BorderSize.Height);
                int inset = LogicalToDeviceUnits(5);
                int title = Math.Max(LogicalToDeviceUnits(25), Font.Height + LogicalToDeviceUnits(3));
                int contentWidth = ClientSize.Width - 2 * SystemInformation.BorderSize.Width;
                int[] captions = MeasureCaptions(contentWidth, inset);
                if (CaptionFont != null && !_keepCaptions)
                    (title, captions) = MetricRowLayout.FitSummary(available, title, Font.Height + 1, captions);

                // remeasure wrapped captions with the scrollbar in place
                if (_keepCaptions && title * Rows.Count + captions.Sum() > available)
                    captions = MeasureCaptions(contentWidth - SystemInformation.VerticalScrollBarWidth, inset);

                bool overflow = title * Rows.Count + captions.Sum() > available;
                int[] heights = MetricRowLayout.Allocate(available, title, captions);
                ScrollBars = overflow ? ScrollBars.Vertical : ScrollBars.None;

                ApplyRowHeights(heights, captions, title, inset);
                FitValueColumn();
                if (!overflow && FirstDisplayedScrollingRowIndex > 0)
                    FirstDisplayedScrollingRowIndex = 0;
            }
            finally
            {
                _fitting = false;
            }
        }

        private void ApplyRowHeights(int[] heights, int[] captions, int titleHeight, int inset)
        {
            foreach (DataGridViewRow row in Rows)
            {
                int height = heights[row.Index];
                int captionHeight = captions[row.Index];

                // use one third of the spare height for the caption
                int spare = height - titleHeight - captionHeight;
                int bottomPadding = captionHeight == 0 ? 0 : captionHeight + spare / 3;
                var padding = new Padding(inset, 0, inset, bottomPadding);

                if (row.DefaultCellStyle.Padding != padding)
                    row.DefaultCellStyle.Padding = padding;

                // reserve space for the icon in the label column only
                var labelPadding = new Padding(inset + KeySize + LogicalToDeviceUnits(4), 0, inset, bottomPadding);
                var label = row.Cells[0];
                if (label.Style.Padding != labelPadding)
                    label.Style.Padding = labelPadding;

                if (row.Height != height)
                    row.Height = height;
            }
        }

        private void FitValueColumn()
        {
            // reserve space for formatted scores before shortening labels
            var column = Columns[1];
            int preferred = column.GetPreferredWidth(DataGridViewAutoSizeColumnMode.AllCellsExceptHeader, true);
            column.MinimumWidth = Math.Max(2, preferred);
        }

        private int[] MeasureCaptions(int contentWidth, int inset)
        {
            var heights = new int[Rows.Count];
            if (CaptionFont == null)
                return heights;

            int width = Math.Max(1, contentWidth - 2 * inset - 4);
            for (int i = 0; i < Math.Min(Metrics.Count, Rows.Count); i++)
            {
                string caption = Metrics[i].Caption;
                if (caption.Length == 0)
                    continue;

                // allow one pixel for the row separator
                heights[i] = 1 + TextRenderer.MeasureText(caption, CaptionFont, new Size(width, int.MaxValue),
                    CaptionFlags).Height;
            }
            return heights;
        }

        protected override void OnCellFormatting(DataGridViewCellFormattingEventArgs e)
        {
            base.OnCellFormatting(e);
            if (e.ColumnIndex != 0 || Columns.Count == 0 || e.Value is not string label)
                return;

            int available = Columns[e.ColumnIndex].Width - (e.CellStyle?.Padding.Horizontal ?? 0) - 4;
            bool Fits(string text) => TextRenderer.MeasureText(text, Font).Width <= available;
            if (Fits(label))
                return;

            // keep the full label in the underlying metric and hover title
            if (label.Equals("DiabetesPedigreeFunction", StringComparison.OrdinalIgnoreCase))
            {
                e.Value = "DPF";
                return;
            }

            var shortName = label.Replace("Negative ", "Neg. ").Replace("Positive ", "Pos. ");
            e.Value = Fits(shortName) ? shortName : label switch
            {
                "Positive precision (PPV)" => "PPV",
                "Negative precision (NPV)" => "NPV",
                "Positive recall (TPR)" => "TPR",
                "Negative recall (TNR)" => "TNR",
                "Ham precision (NPV)" => "Ham precision",
                "Ham recall (TNR)" => "Ham recall",
                "Spam precision (PPV)" => "Spam precision",
                "Spam recall (TPR)" => "Spam recall",
                "Average precision (AP)" => "Avg. precision",
                "Baseline precision" => "Baseline",
                "Mean gap (ECE)" => "Mean gap",
                "Messages inspected" => "Inspected",
                "Spam captured" => "Captured",
                "Reference threshold" => "Reference",
                "Selected threshold" => "Selected",
                _ => shortName
            };
        }

        private int KeySize => LogicalToDeviceUnits(16);

        protected override void OnRowPostPaint(DataGridViewRowPostPaintEventArgs e)
        {
            base.OnRowPostPaint(e);
            var row = Rows[e.RowIndex];
            var padding = row.DefaultCellStyle.Padding;

            if (CardAt(e.RowIndex) is { } card)
                DrawMetricIcon(e.Graphics, e.RowIndex, padding, card);

            if (CaptionFont == null || e.RowIndex >= Metrics.Count || padding.Bottom == 0)
                return;

            var bounds = e.RowBounds;
            var textArea = new Rectangle(
                bounds.Left + padding.Left + 2,
                bounds.Bottom - padding.Bottom,
                bounds.Width - padding.Horizontal - 4,
                padding.Bottom - 1);
            TextRenderer.DrawText(e.Graphics, Metrics[e.RowIndex].Caption, CaptionFont, textArea, InterfaceTheme.Ink,
                CaptionFlags | TextFormatFlags.PreserveGraphicsClipping);
        }

        private void DrawMetricIcon(Graphics graphics, int rowIndex, Padding padding, PerformanceHover card)
        {
            var cell = GetCellDisplayRectangle(0, rowIndex, false);
            if (cell.IsEmpty)
                return;

            int titleHeight = cell.Height - padding.Bottom;
            int side = Math.Min(KeySize, Math.Min(cell.Width - padding.Horizontal, titleHeight - 2));
            if (side <= 0)
                return;

            int x = cell.Left + padding.Left;
            int y = cell.Top + (titleHeight - side) / 2;
            Color ink = SystemInformation.HighContrast ? SystemColors.WindowText : card.Swatch;
            if (Icons != null)
            {
                var id = InterfaceIcons.ForMetric(card.Id);
                graphics.DrawImageUnscaled(Icons.Get(id, side, tint: ink), x, y);
            }
            else
            {
                using var brush = new SolidBrush(ink);
                graphics.FillRectangle(brush, x, y, side, side);
            }
        }
    }

    /// <summary>
    /// calculates row heights from metric names and captions
    /// </summary>
    internal static class MetricRowLayout
    {
        /// <summary>
        /// reduces the space above each caption before hiding captions that cannot fit
        /// </summary>
        internal static (int Title, int[] Captions) FitSummary(
            int available, int title, int minimumTitle, int[] captions)
        {
            if (captions.Length == 0)
                return (title, captions);

            int space = available - captions.Sum();
            if (space >= minimumTitle * captions.Length)
                return (Math.Min(title, space / captions.Length), captions);

            int compact = Math.Clamp(available / captions.Length, minimumTitle, title);
            return (compact, new int[captions.Length]);
        }

        /// <summary>
        /// distributes extra space among the shortest rows first
        /// </summary>
        internal static int[] Allocate(int available, int nameHeight, int[] captions)
        {
            var heights = new int[captions.Length];
            for (int i = 0; i < heights.Length; i++)
                heights[i] = nameHeight + captions[i];

            int spare = available - heights.Sum();
            while (spare > 0 && heights.Length > 0)
            {
                int shortest = heights.Min();
                int nextHeight = heights.Where(h => h > shortest).DefaultIfEmpty(available).Min();
                int shortestCount = heights.Count(h => h == shortest);
                int increment = Math.Min(nextHeight - shortest, Math.Max(1, spare / shortestCount));

                for (int i = 0; i < heights.Length && spare > 0; i++)
                {
                    if (heights[i] != shortest)
                        continue;

                    heights[i] += increment;
                    spare -= increment;
                }
            }
            return heights;
        }
    }
}
