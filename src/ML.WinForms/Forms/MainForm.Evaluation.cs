using System.Windows.Forms.DataVisualization.Charting;
using ML.Evaluation;
using ML.Models;
using ML.Visualization;
using ML.WinForms.Presentation;
using ML.WinForms.Presentation.HoverCards;
using static ML.Visualization.EvaluationChartNames;

namespace ML.WinForms
{
    public partial class MainForm
    {
        private ModelTrainingResult? _result;
        private string _selectedEvaluationChart = "";

        /// <summary>
        /// shows test scores and enables the result views available for this run
        /// </summary>
        private void DisplayResults(ModelTrainingResult result)
        {
            // clear the result while the selector raises change events
            _result = null;
            resultsViewComboBox.Items.Clear();
            foreach (var view in ResultView.Available(result))
                resultsViewComboBox.Items.Add(view);
            bool selectable = resultsViewComboBox.Items.Count > 1;
            resultsTitleLabel.Text = ResultView.Metrics;
            resultsTitleLabel.Visible = !selectable;
            resultsViewComboBox.Visible = selectable;
            resultsViewComboBox.SelectedIndex = 0;
            _result = result;
            evaluationTitleLabel.Visible = true;
            DisplaySummary();

            Text = ProgramTitle;
            _selectedEvaluationChart = "";
            evaluationChartComboBox.Items.Clear();
            foreach (var chart in PerformanceDescription.AvailableCharts(result))
                evaluationChartComboBox.Items.Add(chart);
            if (evaluationChartComboBox.Items.Count > 0)
            {
                evaluationChartComboBox.SelectedIndex = 0;
                return;
            }

            chartExplanationView.Present(Explanation.ForChart(
            [
                new("Evaluation charts", "are available only for datasets with two classes."),
                new("The metrics above", "summarize performance across all classes.")
            ]), [IconId.Performance, IconId.Metrics]);
        }

        /// <summary>
        /// updates the summary table and its guide without changing the evaluation chart
        /// </summary>
        private void DisplaySummary(bool showGuide = false)
        {
            if (_result == null || resultsViewComboBox.SelectedItem is not ResultView view)
                return;

            _hoverCardHost.Dismiss();
            var presentation = new ResultsPresenter(_featureColors).Create(_result, view);
            if (modelComboBox.SelectedItem is string algorithm)
                modelSummaryView.Present(ModelDescription.GetDescription(algorithm, _result), presentation, showGuide);
            modelMetricsTable.ShowSummary(presentation, _fonts.Heading);

            modelMetricsTable.Visible = true;
            resultsHintLabel.Visible = false;
        }

        private void ShowChartResults(IconId chart, Explanation text, IReadOnlyList<MetricRow> rows)
        {
            evaluationMetricsTable.ShowRows(rows, _fonts.Metric);
            UpdatePerformancePanel();
            chartExplanationView.Present(text, InterfaceIcons.ForChart(chart, _result?.IsSms == true));
            evaluationChart.BorderlineDashStyle = ChartDashStyle.NotSet;
        }

        private void ResetResults()
        {
            _result = null;
            evaluationTitleLabel.Visible = false;
            Text = ProgramTitle;
            resultsViewComboBox.Visible = false;
            resultsViewComboBox.Items.Clear();
            if (modelComboBox.SelectedItem is string algorithm)
                modelSummaryView.Present(ModelDescription.GetDescription(algorithm,
                    smsPreview: _dataSet?.IsSms == true));
            else
                modelSummaryView.ClearExplanation();
            resultsTitleLabel.Visible = false;
            resultsTitleLabel.Text = "";
            resultsHintLabel.Text = "";
            resultsHintLabel.Visible = true;
            modelMetricsTable.ClearMetrics();
            modelMetricsTable.Visible = false;

            _selectedEvaluationChart = "";
            evaluationChartComboBox.Items.Clear();
            evaluationChartComboBox.Enabled = false;
            ResetEvaluation();
        }

        private void ResetEvaluation()
        {
            _hoverCardHost.Dismiss();
            ClearChart(evaluationChart);
            evaluationMetricsTable.ClearMetrics();
            chartExplanationView.ClearExplanation();
            UpdatePerformancePanel();
        }

        private void EvaluationChartComboBox_SelectedIndexChanged(object? sender, EventArgs e)
        {
            string? selected = evaluationChartComboBox.SelectedItem?.ToString();
            if (selected == null || selected == _selectedEvaluationChart)
                return;

            _hoverCardHost.Dismiss();
            try
            {
                switch (_result, selected)
                {
                    case (ModelTrainingResult.Binary binary, ClassMetrics):
                        ShowBinaryClassMetrics(binary.TestCounts);
                        break;
                    case (ModelTrainingResult.Binary binary, RocCurve):
                        ShowRocCurve(binary.Roc, binary.TestCounts);
                        break;
                    case (ModelTrainingResult.Textual { Roc: { } other } textualResult, RocCurve):
                        ShowRocCurve(other, textualResult.TestCounts);
                        break;
                    case (ModelTrainingResult matrixResult, ConfusionMatrix):
                        ShowConfusionMatrix(matrixResult);
                        break;
                    case (ModelTrainingResult.Textual { SmsGains: { } gains }, CumulativeGains):
                        ShowTextualSmsGains(gains);
                        break;
                    case (ModelTrainingResult { PrecisionRecall: { } curve } result, PrecisionRecallCurve):
                        ShowPrecisionRecall(curve, result);
                        break;
                    default:
                        return;
                }
                _fonts.Charts.Apply(evaluationChart);
                _selectedEvaluationChart = selected;
            }
            catch (Exception ex)
            {
                _selectedEvaluationChart = "";
                ResetEvaluation();
                ShowWarning("Could not display results", ex);
            }
        }

        private void ShowBinaryClassMetrics(SharedClassConfusionMatrix counts)
        {
            BinaryClassMetricsChart.Show(counts, evaluationChart);
            var explanation = PerformanceDescription.GetBinaryClassMetricsDescription(counts);
            ShowChartResults(IconId.ClassMetrics, explanation, PerformanceDescription.GetBinaryClassMetricsRows(counts));
            PerformanceHoverBinding.BinaryClassMetrics(evaluationChart, evaluationMetricsTable, explanation, counts);
        }

        private void ShowRocCurve(SharedClassRocData roc, SharedClassConfusionMatrix counts)
        {
            SharedClassRocChart.Show(roc, evaluationChart);
            ShowChartResults(IconId.RocCurve, PerformanceDescription.GetRocCurveDescription(),
                PerformanceDescription.GetRocCurveRows(roc.Auc));
            PerformanceHoverBinding.Roc(evaluationChart, evaluationMetricsTable, counts);
        }

        /// <summary>
        /// marks the test result on the PR curve when precision is defined
        /// </summary>
        private void ShowPrecisionRecall(SharedClassPrecisionRecallData data, ModelTrainingResult result)
        {
            var counts = result.TestCounts;
            var selected = data.OperatingPoint(counts.TruePositives, counts.FalsePositives);
            double? decisionCutoff = result is ModelTrainingResult.Binary binary
                ? binary.Model.Threshold : result.Validation?.Threshold;

            SharedClassPrecisionRecallChart.Show(data, result.Target, evaluationChart, selected);
            ShowChartResults(IconId.PrecisionRecallCurve, PerformanceDescription.GetPrecisionRecallDescription(result, selected != null),
                PerformanceDescription.GetPrecisionRecallRows(data, result));
            PerformanceHoverBinding.PrecisionRecall(
                evaluationChart, evaluationMetricsTable, data, result, selected, counts, decisionCutoff);
        }

        private void ShowConfusionMatrix(ModelTrainingResult result)
        {
            var counts = result.TestCounts;
            SharedClassConfusionMatrixChart.Show(counts, evaluationChart, result.FirstLabel, result.SecondLabel, result.IsSms);
            var explanation = PerformanceDescription.GetConfusionMatrixDescription(counts, result);
            var rows = result.IsSms ? PerformanceDescription.GetTextualSmsMatrixRows(counts) : explanation.WorkedMetrics;
            ShowChartResults(IconId.ConfusionMatrix, explanation, rows);
            PerformanceHoverBinding.Confusion(evaluationChart, evaluationMetricsTable, explanation, result, counts);
        }

        private void ShowTextualSmsGains(TextualSmsGainsData gains)
        {
            var series = TextualSmsGainsChart.Show(gains, evaluationChart);
            var review = gains.SpamReview();
            ShowChartResults(IconId.CumulativeGains, PerformanceDescription.GetTextualSmsGainsDescription(),
                PerformanceDescription.GetTextualSmsGainsRows(review));
            PerformanceHoverBinding.TextualSmsGains(series, evaluationMetricsTable, review);
        }
    }
}
