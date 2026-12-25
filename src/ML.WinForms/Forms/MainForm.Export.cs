using System.Windows.Forms.DataVisualization.Charting;
using ML.WinForms.Operations;
using ML.WinForms.Presentation;

namespace ML.WinForms
{
    public partial class MainForm
    {
        private bool _exporting;
        private bool _closeAfterExport;

        private void InitializeExports()
        {
            dataSetChart.ContextMenuStrip = CreateExportMenu(dataSetChart);
            evaluationChart.ContextMenuStrip = CreateExportMenu(evaluationChart);
        }

        private ContextMenuStrip CreateExportMenu(Chart chart)
        {
            var menu = CreateActionMenu();
            menu.ShowImageMargin = true;
            var save = menu.Items.Add("Save chart as PNG…", null, (_, _) => SaveChart(chart));
            menu.Items.Add("Copy chart", null, (_, _) => CopyChart(chart));

            menu.Opening += (_, e) =>
            {
                _hoverCardHost.Dismiss();
                save.Image = _icons.Get(IconId.SaveChart, LogicalToDeviceUnits(16));
                e.Cancel = _exporting || IsLoading || _dataSet == null ||
                    (chart == evaluationChart && (_activeTraining != null || _result?.IsTwoClass != true)) ||
                    !chart.Series.Any(series => series.Points.Count > 0);
            };
            return menu;
        }

        /// <summary>
        /// adds the same caption to saved and copied charts
        /// </summary>
        private ChartExport CreateChartExport(Chart chart)
        {
            var dataSet = _dataSet ?? throw new InvalidOperationException("Open a dataset first.");
            return chart == dataSetChart
                ? ChartExport.ForPreview(dataSet, dataSetChartComboBox.Text)
                : ChartExport.ForTest(dataSet.FilePath, modelComboBox.Text, _selectedEvaluationChart,
                    _result ?? throw new InvalidOperationException("Train a model first."));
        }

        private void CopyChart(Chart chart)
        {
            try
            {
                _hoverCardHost.Dismiss();
                var export = CreateChartExport(chart);
                using var png = new MemoryStream(export.CapturePng(chart, _fonts.Charts));
                using var image = new Bitmap(png);
                Clipboard.SetImage(image);
            }
            catch (Exception ex)
            {
                ShowWarning("Could not copy the chart", ex);
            }
        }

        private async void SaveChart(Chart chart)
        {
            if (_exporting || _dataSet is not { } dataSet)
                return;

            _exporting = true;
            try
            {
                _hoverCardHost.Dismiss();
                var export = CreateChartExport(chart);
                using var picker = new SaveFileDialog
                {
                    Title = "Save chart as PNG",
                    Filter = "PNG image (*.png)|*.png",
                    DefaultExt = "png",
                    AddExtension = true,
                    OverwritePrompt = true,
                    RestoreDirectory = true,
                    FileName = export.FileName
                };

                if (picker.ShowDialog(this) != DialogResult.OK)
                    return;

                string path = picker.FileName;
                if (!string.Equals(Path.GetExtension(path), ".png", StringComparison.OrdinalIgnoreCase))
                    throw new IOException("Choose a file name ending in .png.");

                // capture the chart on the UI thread and write only the PNG bytes in the background
                byte[] image = export.CapturePng(chart, _fonts.Charts);
                await Task.Run(() => ChartFile.Save(path, dataSet.FilePath, stream => stream.Write(image)));
            }
            catch (Exception ex)
            {
                ShowWarning("Could not save the chart", ex);
            }
            finally
            {
                _exporting = false;
                if (_closeAfterExport && !IsDisposed && !Disposing)
                {
                    _closeAfterExport = false;
                    Close();
                }
            }
        }
    }
}
