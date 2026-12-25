using System.Windows.Forms.Automation;
using System.Windows.Forms.DataVisualization.Charting;
using ML.Visualization;

namespace ML.WinForms.Presentation.HoverCards
{
    /// <summary>
    /// shows dataset comparisons over the evaluation chart
    /// and metric calculations in the model performance panel
    /// </summary>
    internal sealed class HoverCardHost : Control
    {
        private readonly MetricCardView _metricView;
        private readonly Form _owner;
        private readonly Control[] _sources;
        private readonly InterfaceFonts _fonts;
        private readonly InterfaceIcons _icons;
        private readonly System.Windows.Forms.Timer _delay = new() { Interval = 160 };
        private readonly Chart _dataSetChart;
        private readonly Chart _evaluationChart;
        private ChartArea? _paintedArea;
        private Rectangle _plot;
        private ChartArea? _comparisonArea;
        private readonly List<(LabelStyle Style, Color Color)> _hiddenLabels = [];
        private Control? _source;
        private object? _target;
        private HoverCard? _card;

        public HoverCardHost(Form owner, InterfaceFonts fonts, InterfaceIcons icons, MetricCardView metricView,
            MetricTable metrics, MetricTable performanceMetrics, ExplanationView guide,
            Chart dataSetChart, Chart evaluationChart)
        {
            _owner = owner;
            _metricView = metricView;
            _dataSetChart = dataSetChart;
            _evaluationChart = evaluationChart;
            _sources = [metrics, performanceMetrics, guide, dataSetChart, evaluationChart];
            _fonts = fonts;
            _icons = icons;
            AccessibleRole = AccessibleRole.ToolTip;
            DoubleBuffered = true;
            TabStop = false;
            SetStyle(ControlStyles.Selectable, false);
            Visible = false;
            owner.Controls.Add(this);
            BringToFront();

            foreach (var source in _sources)
            {
                if (source is Chart chart)
                    chart.GetToolTipText += OnChartTip;
                else if (source is ExplanationView content)
                {
                    content.MouseMove += OnGuideMove;
                    content.VScroll += OnDismiss;
                }
                else if (source is MetricTable table)
                {
                    table.MouseMove += OnMetricMove;
                    table.MetricHelpRequested += OnMetricHelp;
                    table.CurrentCellChanged += OnDismiss;
                    table.Leave += OnDismiss;
                    table.Scroll += OnDismiss;
                }

                source.MouseLeave += OnDismiss;
                source.MouseDown += OnDismiss;
                source.VisibleChanged += OnDismiss;
                source.SizeChanged += OnDismiss;
            }

            _evaluationChart.PostPaint += RememberPlot;
            owner.Deactivate += OnDismiss;
            owner.LocationChanged += OnDismiss;
            owner.ClientSizeChanged += OnDismiss;

            _delay.Tick += (_, _) => DisplayTarget();
        }

        private bool CardVisible => Visible || _metricView.Visible;

        private void OnChartTip(object? sender, ToolTipEventArgs e)
        {
            if (sender is not Chart chart)
                return;

            // Leaving the pie must cancel a pending or visible card immediately.
            if (chart == _dataSetChart && chart.Series.Count == 1 &&
                chart.Series[0].ChartType == SeriesChartType.Pie &&
                e.HitTestResult?.ChartElementType != ChartElementType.DataPoint)
            {
                e.Text = string.Empty;
                Dismiss();
                return;
            }

            object? target = e.HitTestResult?.Object switch
            {
                ChartElement { Tag: BinaryFeatureHover feature } => feature,
                DataPoint { Tag: TextualSmsHover sms } => sms,
                _ => PerformanceHoverBinding.Resolve(e.HitTestResult)
            };

            // use the same card for axis and legend text to avoid a second tooltip
            string text = e.Text ?? string.Empty;
            e.Text = string.Empty;
            if (target == null && !string.IsNullOrWhiteSpace(text))
            {
                string title = e.HitTestResult?.ChartElementType switch
                {
                    ChartElementType.LegendItem => "Chart legend",
                    ChartElementType.Axis or ChartElementType.AxisLabels or ChartElementType.AxisTitle => "Chart scale",
                    _ => "Chart value"
                };
                target = _target is PerformanceHover { Rows.Length: 0 } note &&
                    note.Title == title && note.Explanation == text
                    ? note : new PerformanceHover(MetricId.Information, title, InterfaceTheme.Accuracy, text);
            }

            if (target != null)
                Present(chart, target);
            else if (CardVisible && _source == chart)
            {
                // keep the card visible across small gaps between data points
                _target = null;
                if (!_delay.Enabled)
                    _delay.Start();
            }
            else
                Dismiss();
        }

        private void OnGuideMove(object? sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.None && sender is ExplanationView guide &&
                guide.GuideAt(e.Location) is { } card)
                Present(guide, card);
            else
                Dismiss();
        }

        private void OnMetricMove(object? sender, MouseEventArgs e)
        {
            if (sender is not MetricTable table)
                return;

            if (table.HoverAt(e.Location) is not { } tip)
            {
                Dismiss();
                return;
            }

            Present(table, tip);
        }

        private void OnMetricHelp(object? sender, EventArgs e)
        {
            if (sender is not MetricTable table || table.CurrentHover is not { } tip)
                return;

            Present(table, tip, keyboard: true);
            table.AccessibilityObject.RaiseAutomationNotification(
                AutomationNotificationKind.Other, AutomationNotificationProcessing.MostRecent, tip.PlainText);
        }

        /// <summary>
        /// updates the card in place while the pointer stays in the same chart or table
        /// </summary>
        private void Present(Control source, object target, bool keyboard = false)
        {
            if (_source != source)
            {
                Dismiss();
                if (source == _dataSetChart && !PositionComparison())
                    return;

                _source = source;
            }
            else if (!keyboard && ReferenceEquals(_target, target))
                return;

            _target = target;
            if (keyboard || CardVisible)
                DisplayTarget();
            else if (!_delay.Enabled)
                _delay.Start();
        }

        // capture the plot bounds during painting to exclude axis labels and the legend
        private void RememberPlot(object? sender, ChartPaintEventArgs e)
        {
            if (e.ChartElement is not ChartArea area || !area.Visible)
                return;

            var plot = e.ChartGraphics.GetAbsoluteRectangle(e.Position.ToRectangleF());
            _paintedArea = area;
            _plot = Rectangle.FromLTRB((int)Math.Round(plot.Left), (int)Math.Round(plot.Top),
                (int)Math.Round(plot.Right), (int)Math.Round(plot.Bottom));
        }

        /// <summary>
        /// places the card on the evaluation chart or above the dataset when space is limited
        /// </summary>
        private bool PositionComparison()
        {
            Rectangle VisibleArea(Chart chart) => Rectangle.Intersect(_owner.ClientRectangle,
                _owner.RectangleToClient(Screen.FromControl(chart).WorkingArea));
            Rectangle ChartBounds(Chart chart) =>
                _owner.RectangleToClient(chart.RectangleToScreen(chart.ClientRectangle));

            var minimum = DataSetComparisonCardLayout.MinimumForDpi(_dataSetChart.DeviceDpi);
            var bounds = Rectangle.Empty;
            if (_evaluationChart.Visible)
            {
                var chart = ChartBounds(_evaluationChart);
                var area = _evaluationChart.ChartAreas.FirstOrDefault();
                var plot = Rectangle.Empty;
                if (area is { Visible: true } && area == _paintedArea)
                {
                    plot = _plot;
                    plot.Offset(chart.Location);
                }

                bounds = DataSetComparisonCardLayout.InsideChart(minimum, VisibleArea(_evaluationChart), chart, plot);
                if (!bounds.IsEmpty)
                    _comparisonArea = area;
            }

            if (bounds.IsEmpty)
            {
                int clearance = _dataSetChart.Top + _dataSetChart.LogicalToDeviceUnits(6);
                bounds = DataSetComparisonCardLayout.AboveChart(minimum, clearance,
                    VisibleArea(_dataSetChart), ChartBounds(_dataSetChart));
            }

            if (bounds.IsEmpty)
                return false;

            Bounds = bounds;
            return true;
        }

        /// <summary>
        /// selects the display panel from the chart or table that requested the card
        /// </summary>
        private void DisplayTarget()
        {
            _delay.Stop();
            if (_target == null)
            {
                Dismiss();
                return;
            }

            if (_source != _dataSetChart && _target is PerformanceHover tip)
            {
                _metricView.Present(tip);
                return;
            }

            using var graphics = _dataSetChart.CreateGraphics();
            if (_target is PerformanceHover note)
            {
                _card = new MetricCard(note, _fonts, _icons, graphics, _dataSetChart.DeviceDpi, ClientSize);
                AccessibleName = note.Title;
                AccessibleDescription = note.PlainText;
            }
            else
            {
                DataSetComparison comparison = _target switch
                {
                    BinaryFeatureHover feature => new BinaryFeatureComparison(feature),
                    TextualSmsHover sms => new TextualSmsComparison(sms),
                    _ => throw new InvalidOperationException("Expected a feature or message comparison.")
                };
                _card = new DataSetComparisonCard(comparison, _fonts, graphics, _dataSetChart.DeviceDpi, ClientSize);
                AccessibleName = comparison.Title;
                AccessibleDescription = comparison.PlainText;
            }

            if (!Visible && _comparisonArea != null)
                HidePercentages(_comparisonArea);

            Show();
            Invalidate();
        }

        // hide percentages without changing the plot margins
        private void HidePercentages(ChartArea area)
        {
            foreach (var axis in new[] { area.AxisX, area.AxisY })
            {
                var style = axis.LabelStyle;
                if (!style.Format.StartsWith("P", StringComparison.OrdinalIgnoreCase))
                    continue;

                _hiddenLabels.Add((style, style.ForeColor));
                style.ForeColor = Color.Transparent;
            }
        }

        private void RestorePercentages()
        {
            _comparisonArea = null;
            foreach (var (style, color) in _hiddenLabels)
                style.ForeColor = color;
            _hiddenLabels.Clear();
        }

        private void OnDismiss(object? sender, EventArgs e) => Dismiss();

        /// <summary>
        /// closes the card before Escape can cancel loading or training
        /// </summary>
        internal bool TryDismiss()
        {
            bool shown = CardVisible;
            Dismiss();
            return shown;
        }

        public void Dismiss()
        {
            if (_source == null)
                return;

            _delay.Stop();
            _source = null;
            _target = null;
            _card = null;
            RestorePercentages();
            _metricView.Dismiss();
            AccessibleName = AccessibleDescription = null;
            Hide();
        }

        protected override void OnPaint(PaintEventArgs e) => _card?.Draw(e.Graphics);

        // pass mouse input through to the chart below
        protected override void WndProc(ref Message m)
        {
            const int WmNcHitTest = 0x0084;
            const int HtTransparent = -1;

            if (m.Msg == WmNcHitTest)
                m.Result = HtTransparent;
            else
                base.WndProc(ref m);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                foreach (var source in _sources)
                {
                    if (source is Chart chart)
                        chart.GetToolTipText -= OnChartTip;
                    else if (source is ExplanationView content)
                    {
                        content.MouseMove -= OnGuideMove;
                        content.VScroll -= OnDismiss;
                    }
                    else if (source is MetricTable table)
                    {
                        table.MouseMove -= OnMetricMove;
                        table.MetricHelpRequested -= OnMetricHelp;
                        table.CurrentCellChanged -= OnDismiss;
                        table.Leave -= OnDismiss;
                        table.Scroll -= OnDismiss;
                    }

                    source.MouseLeave -= OnDismiss;
                    source.MouseDown -= OnDismiss;
                    source.VisibleChanged -= OnDismiss;
                    source.SizeChanged -= OnDismiss;
                }
                _evaluationChart.PostPaint -= RememberPlot;
                if (!_evaluationChart.IsDisposed)
                    RestorePercentages();
                _owner.Deactivate -= OnDismiss;
                _owner.LocationChanged -= OnDismiss;
                _owner.ClientSizeChanged -= OnDismiss;
                _delay.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
