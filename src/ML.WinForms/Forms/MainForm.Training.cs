using ML.Data;
using ML.Evaluation;
using ML.WinForms.Operations;
using ML.WinForms.Presentation;

namespace ML.WinForms
{
    public partial class MainForm
    {
        private const string TrainModelText = "Train the model";
        private const string CancelTrainingText = "Cancel training";
        private const string CancellingText = "Canceling";

        private readonly BackgroundOperation<ModelTrainingResult> _training = new();
        private CancellationTokenSource? _activeTraining;

        private async void TrainButton_Click(object? sender, EventArgs e)
        {
            if (_activeTraining != null)
            {
                CancelPendingWork();
                return;
            }

            try
            {
                await TrainSelectedModelAsync();
            }
            catch (Exception ex)
            {
                if (!IsDisposed && !Disposing)
                    MessageBox.Show(this, WarningText(ex), "Training failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        /// <summary>
        /// trains the selected model on the prepared data and displays its test results
        /// </summary>
        private async Task TrainSelectedModelAsync()
        {
            if (PendingWork != null || IsDisposed || Disposing)
                return;

            if (_dataSet is not { } dataSet || modelComboBox.SelectedItem is not string algorithm)
                return;

            using var run = new CancellationTokenSource();
            _activeTraining = run;

            // ignore progress messages queued by an earlier run
            var progress = new Progress<string>(message =>
            {
                if (_activeTraining == run && !run.IsCancellationRequested && !IsDisposed && !Disposing)
                    ShowTrainingStage(message);
            });

            try
            {
                ResetResults();
                UpdateWorkControls();
                resultsTitleLabel.Text = "Training";
                resultsTitleLabel.Visible = true;
                evaluationTitleLabel.Visible = true;
                ShowTrainingStage(_training.IsFinishing
                    ? "Waiting for the previous run to finish"
                    : "Preparing training data");
                var featureNames = dataSet.BinaryFeatures?.Select(feature => feature.Name).ToArray();
                var result = await _training.RunAsync(
                    token => ModelTrainingService.Train(algorithm, dataSet.TrainingData, dataSet.TestData,
                        progress, featureNames, token), run.Token);

                if (result == null || IsDisposed || Disposing || run.IsCancellationRequested)
                    return;

                DisplayResults(result);
            }
            catch (OperationCanceledException) when (run.IsCancellationRequested)
            {
                // restore the controls in the finally block after cancellation
            }
            catch
            {
                if (IsDisposed || Disposing || run.IsCancellationRequested)
                    return;
                ResetResults();
                resultsHintLabel.Text = "Training failed. Check the dataset and try again.";
                throw;
            }
            finally
            {
                _activeTraining = null;
                if (!IsDisposed && !Disposing)
                {
                    if (run.IsCancellationRequested)
                    {
                        ResetResults();
                        ShowTrainingStage("Training canceled");
                    }
                    UpdateWorkControls();
                }
            }
        }

        private void ShowTrainingStage(string message)
        {
            resultsHintLabel.Text = message;
            Text = $"{ProgramTitle}   |   {message}";
        }

        private void PopulateModels(DataSetKind kind)
        {
            modelComboBox.Items.Clear();
            modelComboBox.Items.AddRange(ModelDescription.AvailableModels(kind));
            modelComboBox.SelectedIndex = 0;
        }

        private void ModelComboBox_SelectedIndexChanged(object? sender, EventArgs e)
        {
            if (modelComboBox.SelectedItem is string)
                ResetResults();
        }
    }
}
