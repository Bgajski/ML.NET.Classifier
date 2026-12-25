using System.Runtime.CompilerServices;
using System.Windows.Forms.DataVisualization.Charting;
using ML.Data;

namespace ML.Visualization
{
    /// <summary>
    /// maps dataset types to chart names and measures
    /// </summary>
    public static class DataSetChartTypeProvider
    {
        public const string ScaledMean = "Scaled mean";
        public const string FeatureTotal = "Feature total";
        public const string Pie = "Pie chart";

        /// <summary>
        /// lists the available charts in display order
        /// </summary>
        public static string[] GetAvailableChartTypes(DataSetKind kind) => kind switch
        {
            DataSetKind.Binary => [ScaledMean, FeatureTotal],
            DataSetKind.Textual => [Pie],
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };

        /// <summary>
        /// identifies charts that use feature totals
        /// </summary>
        public static bool UsesTotals(string chartName) =>
            chartName == FeatureTotal;

        /// <summary>
        /// maps the selected chart to its WinForms series type
        /// </summary>
        public static SeriesChartType GetChartTypeFromName(string chartName)
        {
            return chartName switch
            {
                ScaledMean or FeatureTotal => SeriesChartType.Column,
                Pie => SeriesChartType.Pie,
                _ => throw new SwitchExpressionException(unmatchedValue: chartName)
            };
        }
    }

    /// <summary>
    /// defines the chart names shared by the selector and PNG export
    /// </summary>
    public static class EvaluationChartNames
    {
        public const string ClassMetrics = "Precision and recall for both classes";
        public const string RocCurve = "Receiver operating characteristic curve (ROC)";
        public const string ConfusionMatrix = "Confusion matrix";
        public const string PrecisionRecallCurve = "Precision-recall curve (PR)";
        public const string CumulativeGains = "Cumulative gains chart";
    }
}
