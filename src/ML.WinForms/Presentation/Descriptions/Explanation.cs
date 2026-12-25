namespace ML.WinForms.Presentation
{
    /// <summary>
    /// groups the paragraphs and calculations displayed for a model or chart
    /// </summary>
    internal sealed record Explanation
    {
        private Explanation() { }

        public IReadOnlyList<ExplanationSection> ModelRows { get; private init; } = [];
        public string ResultHeading { get; init; } = "";
        public IReadOnlyList<ExplanationSection> ResultRows { get; init; } = [];
        public IReadOnlyList<ExplanationSection> ChartRows { get; private init; } = [];
        public IReadOnlyList<MetricRow> WorkedMetrics { get; init; } = [];

        /// <summary>
        /// displays the same two steps for each classifier
        /// </summary>
        public static Explanation ForModel(string training, string prediction) =>
            new()
            {
                ModelRows = [new("Training", training), new("Prediction", prediction)]
            };

        /// <summary>
        /// groups the chart paragraphs in display order
        /// </summary>
        public static Explanation ForChart(ExplanationSection[] paragraphs)
        {
            if (paragraphs.Length < 2)
                throw new ArgumentException("A chart needs at least two paragraphs.", nameof(paragraphs));

            return new Explanation { ChartRows = Array.AsReadOnly(paragraphs) };
        }
    }

    /// <summary>
    /// combines a heading with its paragraph or shows the paragraph alone
    /// </summary>
    internal sealed record ExplanationSection(string Title, string Text)
    {
        public string InlineText => Title.Length == 0 ? Text : $"{Title} {Text}";
    }

    /// <summary>
    /// pairs a metric and its value with a short caption and a longer explanation
    /// </summary>
    internal sealed record MetricRow(string Label, string Value, string Explanation, string Caption = "")
    {
        internal static string FormatRate(double? rate) => rate?.ToString("P2") ?? "Undefined";
    }

    // these identities do not depend on captions, CSV column names or icon sheet order
    internal enum MetricId
    {
        Metrics, Accuracy, Precision, Recall, F1, MacroAccuracy, MicroAccuracy, LogLoss, MacroF1, ConfidenceInterval,
        Validation, Fold, MeanF1, F1Deviation, ReferenceThreshold, SelectedThreshold,
        Importance, F1Decrease, LogLossIncrease, ShuffleDeviation, Calibration, Brier, Ece, Band,
        Ppv, Npv, Tpr, Tnr, RocAuc, AveragePrecision, BaselinePrecision,
        RocCurve, Gains, PrecisionRecall, ModelResult,
        Inspected, SpamCaptured, SpamFound, Lift, Matrix, TrueNegative, FalsePositive, FalseNegative, TruePositive, Information, NegativeDecrease
    }
}
