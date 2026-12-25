using System.Windows.Forms.DataVisualization.Charting;
using ML.Evaluation;

namespace ML.Visualization
{
    /// <summary>
    /// displays precision at each increase in recall
    /// </summary>
    public static class SharedClassPrecisionRecallChart
    {
        /// <summary>
        /// plots the precision-recall curve and the target class frequency
        /// </summary>
        public static void Show(SharedClassPrecisionRecallData data, string target, Chart chart, SharedClassPrecisionRecallPoint? selected)
        {
            ArgumentNullException.ThrowIfNull(data);
            EvaluationChartStyle.PrepareCurveWithPoints(chart, "Recall", "Precision");

            var curve = EvaluationChartStyle.Line("Precision", ChartPalette.Curve);
            curve.LegendText = "PR curve";
            curve.ToolTip = "Precision and recall";
            curve.LegendToolTip = $"Average precision for {target}  {data.AveragePrecision:P2}";

            // link both ends of each step to the same score cutoff
            double previousRecall = 0;
            foreach (var point in data.Points)
            {
                if (point.Recall > previousRecall)
                    curve.Points.Add(new DataPoint(previousRecall, point.Precision) { Tag = point });
                curve.Points.Add(new DataPoint(point.Recall, point.Precision) { Tag = point });
                previousRecall = point.Recall;
            }

            var markers = EvaluationChartStyle.Markers("PR Points");
            markers.LegendText = "PR points";
            markers.ToolTip = "Recall #VALX{P2}\nPrecision #VALY{P2}";
            markers.LegendToolTip = selected == null
                ? "The model predicted no cases in the target class."
                : $"Model result\nPrecision  {selected.Precision:P2}\nRecall  {selected.Recall:P2}\nF1 score  {selected.F1:P2}";

            // reserve the model result before selecting nearby markers
            if (selected != null)
            {
                var marker = new DataPoint(selected.Recall, selected.Precision)
                {
                    Tag = selected,
                    ToolTip = markers.LegendToolTip
                };
                EvaluationChartStyle.Highlight(marker);
                marker.Color = marker.MarkerColor;
                markers.Points.Add(marker);
            }

            var sample = EvaluationChartStyle.SampleMarkers(data.Points,
                point => (point.Recall, point.Precision),
                selected == null ? null : (selected.Recall, selected.Precision));
            foreach (var point in sample)
            {
                markers.Points.Add(new DataPoint(point.Recall, point.Precision)
                {
                    Color = markers.Color,
                    Tag = point
                });
            }

            var baseline = EvaluationChartStyle.Baseline("Baseline", ChartPalette.Baseline, data.Baseline, data.Baseline);
            baseline.LegendText = "Baseline precision";
            baseline.ToolTip = $"Baseline precision  {data.Baseline:P2}";
            baseline.LegendToolTip = $"Target share of the test set  {data.Baseline:P2}";

            chart.Series.Add(curve);
            chart.Series.Add(markers);
            chart.Series.Add(baseline);
            chart.Invalidate();
        }
    }
}
