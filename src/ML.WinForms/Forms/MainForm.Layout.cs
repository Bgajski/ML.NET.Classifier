using ML.WinForms.Presentation;
using ML.WinForms.Presentation.HoverCards;

namespace ML.WinForms
{
    public partial class MainForm
    {
        private bool _arrangingWorkspace;

        private void InitializeWorkspace()
        {
            ConfigureAppearance();

            viewportPanel.ClientSizeChanged += (_, _) => ArrangeWorkspace();
            DpiChanged += (_, _) => BeginInvoke(ArrangeWorkspace);

            Load += MainForm_Load;
            Shown += (_, _) => ArrangeWorkspace();
            ClearDataSet();
        }

        private void MainForm_Load(object? sender, EventArgs e)
        {
            var work = Screen.FromControl(this).WorkingArea;
            MinimumSize = new Size(
                Math.Min(work.Width, LogicalToDeviceUnits(600)),
                Math.Min(work.Height, LogicalToDeviceUnits(430)));
            Size = new Size(
                Math.Min(LogicalToDeviceUnits(1680), (int)(work.Width * 0.96)),
                Math.Min(LogicalToDeviceUnits(1000), (int)(work.Height * 0.95)));
            Location = new Point(
                work.Left + (work.Width - Width) / 2,
                work.Top + (work.Height - Height) / 2);
            ArrangeWorkspace();
        }

        /// <summary>
        /// arranges the dataset and model panels side by side at the current display scale
        /// </summary>
        private void ArrangeWorkspace()
        {
            if (_arrangingWorkspace || WindowState == FormWindowState.Minimized || IsDisposed)
                return;

            _arrangingWorkspace = true;
            canvasPanel.SuspendLayout();
            try
            {
                // recalculate the available space when either scrollbar appears or disappears
                var layout = new WorkspaceLayout(viewportPanel.ClientSize, DeviceDpi);
                for (int pass = 0; pass < 3; pass++)
                {
                    var before = viewportPanel.ClientSize;
                    canvasPanel.Size = layout.Canvas;
                    if (before == viewportPanel.ClientSize)
                        break;

                    layout = new WorkspaceLayout(viewportPanel.ClientSize, DeviceDpi);
                }

                headerPanel.Bounds = layout.Header;
                columnDividerPanel.SetBounds(layout.DividerX, 0, layout.Px(2), layout.Canvas.Height);
                trainingProgressBar.SetBounds(0, 0, layout.Canvas.Width, layout.Px(5));

                dataSetPanel.Bounds = layout.Data;
                distributionPanel.Bounds = layout.Distribution;
                trainingPanel.Bounds = layout.Training;
                evaluationPanel.Bounds = layout.Evaluation;

                ArrangeHeader(layout);
                ArrangeDataSet(layout);
                ArrangeModel(layout);
            }
            finally
            {
                canvasPanel.ResumeLayout(false);
                _arrangingWorkspace = false;
            }
        }

        private void ArrangeHeader(WorkspaceLayout layout)
        {
            int width = headerPanel.Width;
            int rowHeight = layout.Px(29);
            // keep the header independent of previous button bounds during repeated layouts
            // reserve room for the Cancel caption even when the CSV button is idle
            bool compact = width < layout.Px(420);
            int gap = layout.Px(compact ? 4 : 6);
            int selectWidth = layout.Px(compact ? 84 : 88);
            int actionWidth = layout.Px(compact ? 156 : 166);
            int rightEdge = width - actionWidth - gap;
            exitButton.SetBounds(width - actionWidth, 0, actionWidth, rowHeight);
            resetButton.SetBounds(width - actionWidth, headerPanel.Height - rowHeight, actionWidth, rowHeight);

            programTitleLabel.SetBounds(0, 0, rightEdge, rowHeight);
            int logoHeight = programTitleLabel.ClientSize.Height;
            int logoWidth = (int)Math.Round((double)logoHeight * _programLogo.Width / _programLogo.Height);
            _logoBounds = new Rectangle(0, 0, logoWidth, logoHeight);
            programTitleLabel.Padding = new Padding(logoWidth + gap, 0, gap, 0);

            const string fullTitle = "ML.NET.Classifier: Training and Evaluating Models";
            int measured = TextRenderer.MeasureText(fullTitle, programTitleLabel.Font).Width;
            int available = programTitleLabel.ClientSize.Width - programTitleLabel.Padding.Horizontal;
            programTitleLabel.Text = measured <= available ? fullTitle : ProgramTitle;

            openCsvButton.SetBounds(0, headerPanel.Height - rowHeight, selectWidth, rowHeight);
            fileNameLabel.SetBounds(selectWidth + gap, openCsvButton.Top, rightEdge - selectWidth - gap, rowHeight);
        }

        private void ArrangeDataSet(WorkspaceLayout layout)
        {
            dataSetGrid.Bounds = dataSetPanel.ClientRectangle;
            dataSetHintLabel.Bounds = dataSetGrid.Bounds;

            int width = distributionPanel.Width;
            int selectorWidth = Math.Clamp((int)(width * 0.36), layout.Px(208), layout.Px(236));
            PlaceSelector(dataSetChartComboBox, 0, selectorWidth, layout.Px(29));
            int infoLeft = selectorWidth + layout.Px(6);
            dataSetInfoLabel.SetBounds(infoLeft, 0, width - infoLeft, layout.Px(29));
            if (_dataSet is { PreviewEdited: false } dataSet && !_invalidPreview)
                SetDataSetInfo(dataSet);
            dataSetChart.SetBounds(0, layout.Px(34), width, distributionPanel.Height - layout.Px(34));
        }

        // keep the icon and the widest caption on one line in every training state
        private int SizeTrainingButton(WorkspaceLayout layout, int availableWidth)
        {
            if (!trainButton.IsHandleCreated)
                return layout.Px(174);

            using var graphics = trainButton.CreateGraphics();
            int Measure(string caption) => TextRenderer.MeasureText(graphics, caption, trainButton.Font,
                Size.Empty, TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix).Width;
            int widest = Math.Max(Measure(TrainModelText), Math.Max(Measure(CancelTrainingText), Measure(CancellingText)));

            // include the actual icon, gap and flat button border, excluding the previous layout's inset
            int nativeWidth = trainButton.GetPreferredSize(Size.Empty).Width - trainButton.Padding.Horizontal;
            int iconWidth = trainButton.Image?.Width ?? 0;
            int contentWidth = widest + Math.Max(iconWidth + layout.Px(10), nativeWidth - Measure(trainButton.Text));
            int preferred = Math.Clamp(availableWidth, layout.Px(158), layout.Px(174));
            int width = Math.Max(preferred, contentWidth + 2 * layout.Px(8));
            trainButton.Padding = new Padding((width - contentWidth) / 2, 0, 0, 0);
            return width;
        }

        private void ArrangeModel(WorkspaceLayout layout)
        {
            int chartWidth = trainingPanel.Width - layout.Padding - layout.ResultsWidth;
            int selectorSpace = layout.Px(202);
            int buttonWidth = SizeTrainingButton(layout, chartWidth - selectorSpace);

            // keep space for the model name and dropdown arrow on narrow screens
            int available = trainingPanel.Width - layout.Padding - layout.Px(260);
            chartWidth = Math.Max(chartWidth, Math.Min(available, buttonWidth + selectorSpace));
            int resultsLeft = chartWidth + layout.Padding;
            int resultsWidth = trainingPanel.Width - resultsLeft;
            int rowHeight = layout.Px(29);
            int contentTop = layout.Px(34);

            // shorten the heading before reducing the space for the model name
            int titleWidth = Math.Min(layout.Px(172), chartWidth - buttonWidth - selectorSpace);
            const string modelLabel = "Supported models";
            int measured = TextRenderer.MeasureText(modelLabel, modelTitleLabel.Font).Width;
            if (measured + layout.Px(27) > titleWidth)
            {
                titleWidth = titleWidth >= layout.Px(82) ? layout.Px(82) : 0;
                modelTitleLabel.Text = "Model";
            }
            else
                modelTitleLabel.Text = modelLabel;

            modelTitleLabel.Visible = titleWidth > 0;
            modelTitleLabel.SetBounds(0, 0, titleWidth, rowHeight);
            trainButton.SetBounds(chartWidth - buttonWidth, 0, buttonWidth, rowHeight);
            PlaceSelector(modelComboBox, titleWidth, trainButton.Left - titleWidth - layout.Px(6), rowHeight);
            modelSummaryView.SetBounds(0, contentTop, chartWidth, trainingPanel.Height - contentTop);

            resultsTitleLabel.SetBounds(resultsLeft, 0, resultsWidth, rowHeight);
            PlaceSelector(resultsViewComboBox, resultsLeft, resultsWidth, rowHeight);
            modelMetricsTable.SetBounds(resultsLeft, contentTop, resultsWidth, trainingPanel.Height - contentTop);
            resultsHintLabel.Bounds = modelMetricsTable.Bounds;

            PlaceSelector(evaluationChartComboBox, 0, chartWidth, rowHeight);
            evaluationChart.SetBounds(0, contentTop, chartWidth, evaluationPanel.Height - contentTop);
            _fonts.Charts.ApplyLegendFont(evaluationChart);
            evaluationTitleLabel.SetBounds(resultsLeft, 0, resultsWidth, rowHeight);

            // size the table before it receives rows, including when a new run is starting
            int tableTop = evaluationPanel.Height - layout.PerformanceHeight;
            evaluationMetricsTable.SetBounds(resultsLeft, tableTop, resultsWidth, layout.PerformanceHeight);
            metricsTitleLabel.SetBounds(resultsLeft, tableTop - rowHeight, resultsWidth, rowHeight);
            UpdatePerformancePanel();
        }

        // chart selection only changes the contents of the performance panel
        private void UpdatePerformancePanel()
        {
            bool hasMetrics = evaluationMetricsTable.Rows.Count > 0;
            metricsTitleLabel.Visible = evaluationMetricsTable.Visible = hasMetrics;
            int bottom = hasMetrics ? metricsTitleLabel.Top : evaluationPanel.Height;
            chartExplanationFrame.SetBounds(evaluationTitleLabel.Left, evaluationChart.Top,
                evaluationTitleLabel.Width, bottom - evaluationChart.Top);
            _metricCard.Bounds = MetricCardLayout.Bounds(chartExplanationFrame.Bounds, evaluationMetricsTable.Top, DeviceDpi);
        }

        private static void PlaceSelector(ComboBox menu, int x, int width, int rowHeight)
        {
            menu.SetBounds(x, (rowHeight - menu.PreferredHeight) / 2, width, menu.PreferredHeight);
        }

        /// <summary>
        /// positions both work areas using the window size and display scale
        /// </summary>
        private sealed class WorkspaceLayout
        {
            private readonly double _scale;

            /// <summary>
            /// converts logical units at 96 DPI to screen pixels
            /// </summary>
            public int Px(int units) => (int)Math.Round(units * _scale);

            public Size Canvas { get; }
            public Rectangle Header { get; }
            public Rectangle Data { get; }
            public Rectangle Distribution { get; }
            public Rectangle Training { get; }
            public Rectangle Evaluation { get; }
            public int Padding { get; }
            public int ResultsWidth { get; }

            // reserve enough height for four performance metrics
            public int PerformanceHeight => Math.Clamp((int)(Evaluation.Height * 0.32), Px(108), Px(168));

            public int DividerX { get; }

            public WorkspaceLayout(Size client, int dpi)
            {
                _scale = dpi / 96d;

                // keep both panels visible and scroll only below the minimum desktop size
                int width = Math.Max(client.Width, Px(1024));
                int height = Math.Max(client.Height, Px(492));
                Canvas = new Size(width, height);

                bool compact = width < Px(1200);
                int edge = compact ? Px(5) : width >= Px(1450) ? Px(12) : Px(8);
                int gap = compact ? Px(4) : Px(6);
                Padding = compact ? Px(6) : width >= Px(1450) ? Px(10) : Px(8);

                // leave room for the model selector while keeping four preview columns readable
                int columnWidth = width - 4 * edge - Px(2);
                int dataWidth = Math.Clamp(columnWidth - Px(716), (int)(columnWidth * 0.38), (int)(columnWidth * 0.44));
                DividerX = dataWidth + 2 * edge;
                int modelX = DividerX + edge + Px(2);
                int modelWidth = width - edge - modelX;

                Header = new Rectangle(edge, edge, dataWidth, Px(65));
                int dataY = Header.Bottom + gap;

                // align both charts independently of the model description length
                int availableHeight = height - 2 * edge - gap;
                int trainingHeight = Math.Clamp((int)(availableHeight * 0.35), Px(194), Px(320));
                int chartY = edge + trainingHeight + gap;
                int chartHeight = availableHeight - trainingHeight;

                Data = new Rectangle(edge, dataY, dataWidth, edge + trainingHeight - dataY);
                Distribution = new Rectangle(edge, chartY, dataWidth, chartHeight);
                Training = new Rectangle(modelX, edge, modelWidth, trainingHeight);
                Evaluation = new Rectangle(modelX, chartY, modelWidth, chartHeight);
                ResultsWidth = Math.Clamp((int)Math.Round(modelWidth * 0.35), Px(300), Px(425));
            }
        }
    }
}
