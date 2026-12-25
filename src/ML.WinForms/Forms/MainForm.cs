using System.Windows.Forms.DataVisualization.Charting;
using ML.Visualization;
using ML.WinForms.Presentation;
using ML.WinForms.Presentation.HoverCards;

namespace ML.WinForms
{
    /// <summary>
    /// manages the CSV preview, model training and evaluation charts
    /// </summary>
    public partial class MainForm : Form
    {
        private const string ProgramTitle = "ML.NET.Classifier";

        private readonly HoverCardHost _hoverCardHost;
        private readonly MetricCardView _metricCard;

        // the form starts a load or a training run only when the other operation is idle
        private CancellationTokenSource? PendingWork => _activeLoading ?? _activeTraining;

        public MainForm()
        {
            InitializeComponent();
            _metricCard = new MetricCardView(_fonts, _icons);
            evaluationPanel.Controls.Add(_metricCard);
            _metricCard.BringToFront();
            _hoverCardHost = new HoverCardHost(this, _fonts, _icons, _metricCard,
                modelMetricsTable, evaluationMetricsTable, modelSummaryView.Content, dataSetChart, evaluationChart);

            InitializeEventHandlers();
            InitializeWorkspace();
            InitializeExports();
        }

        private void InitializeEventHandlers()
        {
            openCsvButton.Click += OpenCsvButton_Click;
            resetButton.Click += ResetButton_Click;
            exitButton.Click += (_, _) => Close();

            dataSetChartComboBox.SelectedIndexChanged += (_, _) => DrawDataSetChart();
            modelComboBox.SelectedIndexChanged += ModelComboBox_SelectedIndexChanged;
            trainButton.Click += TrainButton_Click;

            resultsViewComboBox.SelectedIndexChanged += (_, _) => DisplaySummary(showGuide: true);
            evaluationChartComboBox.SelectedIndexChanged += EvaluationChartComboBox_SelectedIndexChanged;
            viewportPanel.Scroll += (_, _) => _hoverCardHost.Dismiss();

            FormClosing += MainForm_FormClosing;
            Disposed += (_, _) => PendingWork?.Cancel();
        }

        /// <summary>
        /// cancels loading or training on a close request and leaves the form open
        /// waits for an active PNG export before closing
        /// </summary>
        private void MainForm_FormClosing(object? sender, FormClosingEventArgs e)
        {
            if (e.CloseReason is not (CloseReason.UserClosing or CloseReason.ApplicationExitCall))
                return;

            if (CancelPendingWork())
                e.Cancel = true;
            else if (_exporting)
            {
                e.Cancel = true;
                _closeAfterExport = true;
            }
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape && !dataSetChartComboBox.DroppedDown &&
                !evaluationChartComboBox.DroppedDown && !resultsViewComboBox.DroppedDown &&
                !dataSetGrid.IsCurrentCellInEditMode && (_hoverCardHost.TryDismiss() || CancelPendingWork()))
                return true;

            return base.ProcessCmdKey(ref msg, keyData);
        }

        // keep repeated close requests from exiting during cancellation
        private bool CancelPendingWork()
        {
            var operation = PendingWork;
            if (operation == null)
                return false;

            if (!operation.IsCancellationRequested)
            {
                operation.Cancel();
                if (operation != PendingWork)
                    return true;

                UpdateWorkControls();
                if (IsLoading)
                    Text = $"{ProgramTitle}   |   Canceling file load";
                else
                    ShowTrainingStage("Canceling training");
            }
            return true;
        }

        /// <summary>
        /// updates the progress bar and available actions during loading and training
        /// </summary>
        private void UpdateWorkControls()
        {
            bool training = _activeTraining != null;
            bool busy = PendingWork != null;
            bool ready = !busy && _dataSet != null;
            bool cancelling = PendingWork?.IsCancellationRequested == true;

            resetButton.Enabled = exitButton.Enabled = !busy;
            openCsvButton.Enabled = !training && !cancelling;
            openCsvButton.Text = IsLoading ? "Cancel" : "CSV";
            openCsvButton.AccessibleName = IsLoading ? (cancelling ? "Canceling file load" : "Cancel file load") : "Open CSV file";

            modelComboBox.Enabled = ready;
            trainButton.Enabled = ready || (training && !cancelling);
            trainButton.Text = training ? (cancelling ? CancellingText : CancelTrainingText) : TrainModelText;
            evaluationChartComboBox.Enabled = !busy && _result != null && evaluationChartComboBox.Items.Count > 0;
            StyleButton(openCsvButton);
            StyleButton(trainButton);
            trainingProgressBar.MarqueeAnimationSpeed = busy ? 28 : 0;
            trainingProgressBar.Visible = busy;
        }

        private void ShowWarning(string title, Exception error)
        {
            if (!IsDisposed && !Disposing)
                MessageBox.Show(this, WarningText(error), title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        // windows file errors can use the system language. Preserve the CSV reader's own diagnostics
        private static string WarningText(Exception error) => error switch
        {
            UnauthorizedAccessException => "Access denied. Check the file permissions or choose another location.",
            FileNotFoundException => "The file could not be found. Check its name and location.",
            DirectoryNotFoundException => "The folder could not be found. Choose an existing folder.",
            PathTooLongException => "The path is too long. Use a shorter file name or folder path.",
            IOException { HResult: unchecked((int)0x80070020) } =>
                "Another program is using the file. Close it and try again.",
            _ => error.Message
        };

        private static void ClearChart(Chart chart)
        {
            ChartStyle.Clear(chart);
            chart.BackColor = InterfaceTheme.Paper;
            chart.BorderlineColor = InterfaceTheme.Border;
            chart.BorderlineDashStyle = ChartDashStyle.Solid;
            chart.Invalidate();
        }
    }
}
