using System.Windows.Forms.DataVisualization.Charting;
using ML.Evaluation;

namespace ML.Visualization
{
    /// <summary>
    /// plots the ROC curve against the random ranking diagonal
    /// </summary>
    public static class SharedClassRocChart
    {
        /// <summary>
        /// formats ROC AUC consistently across the table, chart and hover cards
        /// </summary>
        public static string FormatAuc(double auc) => auc.ToString("F4");

        /// <summary>
        /// draws the ROC points and marks selected score cutoffs
        /// </summary>
        public static void Show(SharedClassRocData curve, Chart chart)
        {
            ArgumentNullException.ThrowIfNull(curve);

            EvaluationChartStyle.PrepareCurveWithPoints(chart, "False positive rate", "True positive rate");

            var line = EvaluationChartStyle.Line("ROC curve", ChartPalette.Curve);
            line.LegendToolTip = $"ROC AUC  {FormatAuc(curve.Auc)}";
            line.ToolTip = "False positive rate #VALX{P2}\nTrue positive rate #VALY{P2}";

            DataPoint Vertex(int index)
            {
                var point = curve.Points[index];
                return new DataPoint(point.Fpr, point.Tpr) { Tag = curve.CutoffAt(index) };
            }

            for (int index = 0; index < curve.Points.Count; index++)
                line.Points.Add(Vertex(index));

            var markers = EvaluationChartStyle.Markers("ROC points");
            markers.ToolTip = line.ToolTip;
            var indices = Enumerable.Range(0, curve.Points.Count);
            foreach (var index in EvaluationChartStyle.SampleMarkers(indices, i => curve.Points[i]))
                markers.Points.Add(Vertex(index));

            var baseline = EvaluationChartStyle.Baseline("Random ranking", ChartPalette.Baseline, 0, 1);
            baseline.ToolTip = "Random ranking";

            chart.Series.Add(line);
            chart.Series.Add(markers);
            chart.Series.Add(baseline);

            chart.Invalidate();
        }
    }
}
