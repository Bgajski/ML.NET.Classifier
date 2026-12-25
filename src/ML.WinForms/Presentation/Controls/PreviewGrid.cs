using ML.Visualization;
using ML.WinForms.Operations;

namespace ML.WinForms.Presentation
{
    /// <summary>
    /// keeps four numeric columns or the class and message in view
    /// </summary>
    internal sealed class PreviewGrid : DataGridView
    {
        private bool _isTextual;
        private bool _fitting;

        public PreviewGrid()
        {
            DoubleBuffered = true;
            AllowUserToResizeColumns = false;
            AccessibleName = "CSV preview";
            VerticalScrollBar.VisibleChanged += (_, _) => FitColumns();
        }

        internal void ConfigureAppearance(InterfaceFonts fonts, IReadOnlyDictionary<string, Color> featureColors)
        {
            Font = fonts.Small;
            EnableHeadersVisualStyles = false;
            BackgroundColor = InterfaceTheme.Paper;
            BorderStyle = BorderStyle.FixedSingle;
            GridColor = InterfaceTheme.Line;
            ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = InterfaceTheme.Heading,
                ForeColor = InterfaceTheme.Paper,
                Font = fonts.PreviewHeader,
                SelectionBackColor = InterfaceTheme.Accent,
                SelectionForeColor = InterfaceTheme.Paper,
                Padding = new Padding(3)
            };
            ColumnAdded += (_, e) =>
            {
                if (!featureColors.TryGetValue(e.Column.DataPropertyName, out var color))
                    return;

                var style = e.Column.HeaderCell.Style;
                style.BackColor = style.SelectionBackColor = color;
                style.ForeColor = style.SelectionForeColor = InterfaceTheme.Paper;
            };
            RowHeadersDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = InterfaceTheme.Paper,
                ForeColor = InterfaceTheme.Ink,
                SelectionBackColor = InterfaceTheme.Pressed,
                SelectionForeColor = InterfaceTheme.Heading
            };
            SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            DefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = InterfaceTheme.Paper,
                ForeColor = InterfaceTheme.Ink,
                Font = fonts.Small,
                SelectionBackColor = InterfaceTheme.Selected,
                SelectionForeColor = InterfaceTheme.Ink,
                Padding = new Padding(3, 0, 3, 0)
            };
            RowHeadersVisible = true;
            RowHeadersWidth = LogicalToDeviceUnits(30);
            RowHeadersWidthSizeMode = DataGridViewRowHeadersWidthSizeMode.DisableResizing;
            RowTemplate.Height = Math.Max(LogicalToDeviceUnits(24), Font.Height + LogicalToDeviceUnits(4));
        }

        internal void ShowDataSet(LoadedDataSet dataSet)
        {
            _isTextual = dataSet.BinaryFeatures == null;
            AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None;
            DataSource = dataSet.Table;

            if (_isTextual)
            {
                foreach (int index in dataSet.Checks.EmptyTextColumns)
                    Columns[index].Visible = false;

                // keep the class visible while reading any additional CSV fields
                Columns[0].Frozen = true;
                Columns[0].HeaderText = "Class";
                Columns[1].HeaderText = "Message";
                foreach (DataGridViewColumn column in Columns)
                {
                    column.HeaderCell.ToolTipText = column.DataPropertyName;
                    if (column.Index > 0)
                    {
                        column.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
                        column.DefaultCellStyle.Padding = new Padding(3);
                    }
                }
            }

            FitColumns();
            if (_isTextual)
                AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.DisplayedCellsExceptHeaders;
            HorizontalScrollingOffset = 0;

            // clear the first row selected by data binding
            CurrentCell = null;
            ClearSelection();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            FitColumns();
        }

        protected override void OnDpiChangedAfterParent(EventArgs e)
        {
            base.OnDpiChangedAfterParent(e);
            FitColumns();
        }

        protected override void OnCellToolTipTextNeeded(DataGridViewCellToolTipTextNeededEventArgs e)
        {
            base.OnCellToolTipTextNeeded(e);
            if (_isTextual && e.RowIndex >= 0 && e.ColumnIndex > 0)
                e.ToolTipText = this[e.ColumnIndex, e.RowIndex].Value?.ToString() ?? "";
        }

        /// <summary>
        /// uses the grid viewport after the row header, borders and scrollbar
        /// </summary>
        private void FitColumns()
        {
            if (_fitting || IsDisposed || Disposing || DataSource == null || ColumnCount < 2)
                return;

            int available = ClientSize.Width - RowHeadersWidth - 2 * SystemInformation.BorderSize.Width;
            if (VerticalScrollBar.Visible)
                available -= VerticalScrollBar.Width;
            if (available < LogicalToDeviceUnits(100))
                return;

            _fitting = true;
            try
            {
                if (_isTextual)
                {
                    int label = Math.Min(LogicalToDeviceUnits(90), available / 4);
                    Columns[0].Width = label;
                    Columns[1].Width = available - label;
                    for (int i = 2; i < ColumnCount; i++)
                        Columns[i].Width = (available - label) / 2;
                    return;
                }

                // repeat the same widths so any four adjacent columns fit exactly
                int count = Math.Min(4, ColumnCount);
                foreach (DataGridViewColumn column in Columns)
                {
                    int slot = column.DisplayIndex % count;
                    int width = available / count + (slot < available % count ? 1 : 0);
                    column.Width = width;

                    string name = column.DataPropertyName;
                    var font = ColumnHeadersDefaultCellStyle.Font ?? Font;
                    int fullWidth = TextRenderer.MeasureText(name, font).Width + LogicalToDeviceUnits(26);
                    column.HeaderText = fullWidth <= width ? name : BinaryDataSetChart.FeatureLabel(name).Label;
                    column.HeaderCell.ToolTipText = name;
                }
            }
            finally
            {
                _fitting = false;
            }
        }
    }
}
