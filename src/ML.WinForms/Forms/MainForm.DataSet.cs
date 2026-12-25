using System.Data;
using System.Windows.Forms.DataVisualization.Charting;
using ML.Data;
using ML.Visualization;
using ML.WinForms.Operations;
using ML.WinForms.Presentation;

namespace ML.WinForms
{
    public partial class MainForm
    {
        private readonly BinaryDataSetChart _binaryDataSetChart = new();
        private readonly TextualDataSetChart _textualDataSetChart = new();
        private bool _previewChanged;
        private bool _invalidPreview;

        private readonly BackgroundOperation<LoadedDataSet> _loading = new();
        private CancellationTokenSource? _activeLoading;
        private LoadedDataSet? _dataSet;
        private readonly Dictionary<string, Color> _featureColors = new(StringComparer.Ordinal);

        private bool IsLoading => _activeLoading != null;

        private async void OpenCsvButton_Click(object? sender, EventArgs e)
        {
            if (IsLoading)
            {
                CancelPendingWork();
                return;
            }

            using var picker = new OpenFileDialog
            {
                Title = "Open CSV file",
                Filter = "CSV files (*.csv)|*.csv|All files (*.*)|*.*",
                RestoreDirectory = true
            };

            if (picker.ShowDialog(this) != DialogResult.OK)
                return;

            try
            {
                await LoadDataSetAsync(picker.FileName);
            }
            catch (Exception ex)
            {
                ShowWarning("Could not load the dataset", ex);
            }
        }

        /// <summary>
        /// loads the CSV in the background and replaces the preview after validation
        /// </summary>
        private async Task LoadDataSetAsync(string filePath, bool includeIdentifiers = false)
        {
            if (PendingWork != null || IsDisposed || Disposing)
                return;

            using var load = new CancellationTokenSource();
            _activeLoading = load;
            bool replacing = false;
            string previousTitle = Text;
            string previousHint = dataSetHintLabel.Text;
            try
            {
                UpdateWorkControls();
                if (_dataSet == null)
                    dataSetHintLabel.Text = "Loading dataset";
                Text = $"{ProgramTitle}   |   Loading {Path.GetFileName(filePath)}";

                var dataSet = await _loading.RunAsync(
                    token => DataSetLoader.Load(filePath, includeIdentifiers, token), load.Token);
                if (dataSet == null || load.IsCancellationRequested || IsDisposed || Disposing)
                    return;

                replacing = true;
                ClearDataSet();
                fileNameLabel.Text = Path.GetFileName(dataSet.FilePath);
                controlToolTip.SetToolTip(fileNameLabel, dataSet.FilePath);
                ShowDataSet(dataSet);
            }
            catch (Exception) when (load.IsCancellationRequested || IsDisposed || Disposing)
            {
                // ignore errors from a cancelled load or a closing form
            }
            catch
            {
                if (replacing)
                    ClearDataSet();
                throw;
            }
            finally
            {
                _activeLoading = null;
                if (!IsDisposed && !Disposing)
                {
                    if (!replacing)
                    {
                        Text = previousTitle;
                        dataSetHintLabel.Text = previousHint;
                    }
                    UpdateWorkControls();
                }
            }
        }

        private void ResetButton_Click(object? sender, EventArgs e)
        {
            if (PendingWork == null)
                ClearDataSet();
        }

        private void ClearDataSet()
        {
            if (_dataSet != null)
            {
                _dataSet.Table.RowChanged -= PreviewRowChanged;
                _dataSet.Table.RowDeleted -= PreviewRowChanged;
            }
            _dataSet = null;
            _featureColors.Clear();
            _previewChanged = false;
            _invalidPreview = false;

            fileNameLabel.Text = "";
            controlToolTip.SetToolTip(fileNameLabel, "");
            dataSetInfoLabel.Text = "";
            dataSetInfoLabel.AccessibleDescription = null;
            dataSetGrid.DataSource = null;
            dataSetHintLabel.Text = "Open a CSV file to train and test a classifier.";
            dataSetHintLabel.Visible = true;

            dataSetChartComboBox.Items.Clear();
            modelComboBox.Items.Clear();
            trainButton.Enabled = modelComboBox.Enabled = dataSetChartComboBox.Enabled = false;

            ClearChart(dataSetChart);
            modelSummaryView.ClearExplanation();
            ResetResults();
        }

        private void ShowDataSet(LoadedDataSet dataSet)
        {
            _dataSet = dataSet;
            dataSet.Table.RowChanged += PreviewRowChanged;
            dataSet.Table.RowDeleted += PreviewRowChanged;

            // match colors by column name because feature importance uses a different order
            if (dataSet.BinaryFeatures is { } features)
            {
                for (int i = 0; i < features.Count; i++)
                    _featureColors[features[i].Name] = BinaryDataSetChart.FeaturePair(i).Dark;
            }

            dataSetGrid.ShowDataSet(dataSet);

            SetDataSetInfo(dataSet);
            dataSetInfoLabel.ContextMenuStrip ??= CreateDataSetMenu();
            dataSetInfoLabel.AccessibleDescription = DataSetDescription.Details(dataSet);
            dataSetHintLabel.Visible = false;
            dataSetChart.BorderlineDashStyle = ChartDashStyle.NotSet;
            PopulateModels(dataSet.Kind);

            // let the first selection trigger the chart update
            PopulateDataSetCharts(dataSet.Kind);
            dataSetChartComboBox.Enabled = true;
        }

        /// <summary>
        /// redraws the chart once after the grid commits a batch of changes
        /// ignores pending edits if the user has switched datasets
        /// </summary>
        private void PreviewRowChanged(object? sender, DataRowChangeEventArgs e)
        {
            if (_previewChanged || IsDisposed || Disposing || _dataSet?.Table != sender)
                return;

            _previewChanged = true;
            if (!IsHandleCreated)
                return;

            BeginInvoke(() =>
            {
                if (!IsDisposed && !Disposing && _previewChanged && _dataSet?.Table == sender)
                    DrawDataSetChart();
            });
        }

        private void DrawDataSetChart()
        {
            if (dataSetChartComboBox.SelectedItem is not string chartName || _dataSet == null)
                return;

            _hoverCardHost.Dismiss();
            if (_previewChanged)
            {
                _previewChanged = false;
                int count = _dataSet.Table.DefaultView.Count;
                string rows = count == 1 ? "1 row" : $"{count:N0} rows";
                dataSetInfoLabel.Text = $"Preview only ({rows})";
                string hint = "Edits affect only the preview chart. Checks and training use the original CSV rows." +
                    Environment.NewLine + DataSetDescription.Details(_dataSet);
                dataSetInfoLabel.AccessibleDescription = hint;
                try
                {
                    _dataSet = _dataSet.RefreshPreview();
                    _invalidPreview = false;
                }
                catch (InvalidOperationException ex)
                {
                    _invalidPreview = true;
                    ClearChart(dataSetChart);
                    dataSetInfoLabel.AccessibleDescription = ex.Message + Environment.NewLine + hint;
                    dataSetInfoLabel.Text = count == 0 ? "Empty preview (0 rows)" : $"Check preview ({rows})";
                    return;
                }
            }

            // keep the chart empty until the edited labels are valid
            if (_invalidPreview)
                return;

            var chartType = DataSetChartTypeProvider.GetChartTypeFromName(chartName);
            if (_dataSet.BinaryFeatures is { } features)
            {
                _binaryDataSetChart.ShowTotals = DataSetChartTypeProvider.UsesTotals(chartName);
                _binaryDataSetChart.DisplayDataOnChart(dataSetChart, features, chartType, _dataSet.LabelColumn);
            }
            else if (_dataSet.TextualDistribution is { } distribution)
            {
                _textualDataSetChart.DisplayDataOnChart(dataSetChart, distribution, chartType);
            }
            _fonts.Charts.Apply(dataSetChart);
        }

        private void PopulateDataSetCharts(DataSetKind kind)
        {
            dataSetChartComboBox.Items.Clear();
            dataSetChartComboBox.Items.AddRange(DataSetChartTypeProvider.GetAvailableChartTypes(kind));
            if (dataSetChartComboBox.Items.Count > 0)
                dataSetChartComboBox.SelectedIndex = 0;
        }

        // shorten the task name before the row count would be clipped
        private void SetDataSetInfo(LoadedDataSet dataSet)
        {
            var (label, compact) = DataSetDescription.Summary(dataSet);
            int width = dataSetInfoLabel.ClientSize.Width - dataSetInfoLabel.Padding.Horizontal;
            dataSetInfoLabel.Text = TextRenderer.MeasureText(label, dataSetInfoLabel.Font).Width <= width
                ? label : compact;
        }

        /// <summary>
        /// keeps split details and CSV checks available on demand without covering the chart
        /// </summary>
        private ContextMenuStrip CreateDataSetMenu()
        {
            var menu = CreateActionMenu();
            var details = menu.Items.Add("Dataset details");
            details.Click += (_, _) => MessageBox.Show(this, dataSetInfoLabel.AccessibleDescription,
                "Dataset details", MessageBoxButtons.OK, MessageBoxIcon.Information);

            var reload = menu.Items.Add("Reload CSV");
            menu.Opening += (_, e) =>
            {
                if (_dataSet == null)
                {
                    e.Cancel = true;
                    return;
                }

                var inputs = _dataSet.BinaryInputs;
                reload.Visible = inputs is { Identifiers.Count: > 0 };
                reload.Enabled = PendingWork == null && !_exporting;
                reload.Text = inputs?.IncludeIdentifiers == true
                    ? "Reload CSV without identifiers and reset results"
                    : "Reload CSV with identifiers and reset results";
            };

            reload.Click += async (_, _) =>
            {
                if (_dataSet is not { BinaryInputs: { Identifiers.Count: > 0 } selection } dataSet)
                    return;

                try
                {
                    await LoadDataSetAsync(dataSet.FilePath, !selection.IncludeIdentifiers);
                }
                catch (Exception ex)
                {
                    ShowWarning("Could not reload the dataset", ex);
                }
            };
            return menu;
        }
    }
}
