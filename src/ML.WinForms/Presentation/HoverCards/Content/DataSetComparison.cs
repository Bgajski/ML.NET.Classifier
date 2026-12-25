using ML.Visualization;

namespace ML.WinForms.Presentation.HoverCards
{
    /// <summary>
    /// stores values for the active pie slice or both classes of a numeric feature
    /// </summary>
    internal abstract class DataSetComparison(string title, params DataSetComparison.Column[] columns)
    {
        internal readonly record struct Column(string Name, Color Color);

        internal sealed record Row(string Label, params string[] Values)
        {
            public bool IsOmission { get; init; }
        }

        public string Title { get; } = title;
        public IReadOnlyList<Column> Columns { get; } = columns;
        public IReadOnlyList<Row> Rows { get; protected init; } = [];
        public string FooterLabel { get; protected init; } = "";
        public string FooterValue { get; protected init; } = "";
        public int? MaximumColumn { get; protected init; }
        public string Notice { get; protected init; } = "";

        // keep full CSV labels and omission notices available to screen readers
        public string PlainText
        {
            get
            {
                var lines = Rows.Select(row => string.Join("   ",
                    Columns.Zip(row.Values, (column, value) => $"{column.Name} {value}").Prepend(row.Label)))
                    .Prepend(Title);
                if (FooterLabel.Length > 0)
                    lines = lines.Append($"{FooterLabel}   {FooterValue}");
                return string.Join(Environment.NewLine, Notice.Length == 0 ? lines : lines.Append(Notice));
            }
        }
    }

    /// <summary>
    /// formats both class summaries from the selected feature
    /// </summary>
    internal sealed class BinaryFeatureComparison : DataSetComparison
    {
        public BinaryFeatureComparison(BinaryFeatureHover target)
            : base(target.Title,
                new(BinaryDataSetChart.OutcomeName(target.Feature.Groups[0].Outcome), target.Light),
                new(BinaryDataSetChart.OutcomeName(target.Feature.Groups[1].Outcome), target.Dark))
        {
            var feature = target.Feature;
            var groups = feature.Groups;

            // distinguish a missing measurement from a recorded zero
            Row Values(string label, Func<int, string> format)
            {
                string Value(int i) => groups[i].Count == 0 ? "No data" : format(i);
                return new Row(label, Value(0), Value(1));
            }

            var scaled = Values(DataSetChartTypeProvider.ScaledMean, i => $"{feature.ScaledMean(i):P2}");
            var total = Values("Sum of valid values", i => Number(groups[i].Total));

            int omitted = groups.Sum(group => group.Omitted);
            string missing = omitted > 0 ? $"Missing or invalid ({omitted:N0})" : "Missing or invalid";
            Rows =
            [
                target.ShowTotals ? total : scaled,
                Values("Mean", i => Mean(groups[i].Mean!.Value)),
                target.ShowTotals ? scaled : total,
                new("Valid values", $"{groups[0].Count:N0}", $"{groups[1].Count:N0}"),
                new(missing, $"{groups[0].Omitted:N0}", $"{groups[1].Omitted:N0}") { IsOmission = omitted > 0 }
            ];
            // Preserve the CSV order while placing the shared maximum under Positive.
            string second = groups[1].Outcome;
            MaximumColumn = second == "1" || (bool.TryParse(second, out bool positive) && positive) ? 1 : 0;
            FooterLabel = feature.HasNegativeValues
                ? "Max. absolute value (both classes)"
                : "Maximum across both classes";
            bool hasValues = groups.Any(g => g.Count > 0);
            FooterValue = hasValues ? Number(feature.MaximumMagnitude) : "No data";
        }

        private static string Mean(double value) =>
            Math.Abs(value) is > 0 and < 0.005 or >= 1e9 ? value.ToString("G4") : value.ToString("N2");

        // Group whole and fractional totals alike. Keep very small nonzero values visible.
        private static string Number(double value) =>
            Math.Abs(value) is > 0 and < 0.001 or >= 1e9
                ? value.ToString("G9")
                : value.ToString("#,##0.######");
    }

    /// <summary>
    /// compares the selected class in the preview with its actual training and test counts
    /// </summary>
    internal sealed class TextualSmsComparison : DataSetComparison
    {
        public TextualSmsComparison(TextualSmsHover target)
            : base(target.IsSpam ? "Spam (unwanted messages)" : "Ham (genuine messages)",
                target.IsSpam ? new Column("Spam", target.SpamColor) : new Column("Ham", target.HamColor))
        {
            var data = target.Distribution;
            var group = target.IsSpam ? data.Spam : data.Ham;
            var rows = new List<Row>
            {
                new(group.Split == null ? "Preview share" : "Original share", $"{(double)group.Count / data.Total:P2}"),
                new("Total messages", $"{group.Count:N0}")
            };
            Rows = rows;
            if (data.Ham.AverageLength != null || data.Spam.AverageLength != null)
                rows.Add(new("Average length", group.AverageLength is double length ? $"{length:N1} chars" : "No data"));

            if (group.Split is not { } split)
            {
                Notice = "Edited preview only. Training and testing use the original CSV.";
                return;
            }

            // Report exclusions before the split. Keep the two slices aligned even if only one has blanks.
            if (data.Ham.Blanks + data.Spam.Blanks > 0)
                rows.Add(new("Blank messages omitted", $"{group.Blanks:N0}") { IsOmission = group.Blanks > 0 });
            rows.Add(new("Duplicates omitted", $"{split.Duplicates:N0}") { IsOmission = split.Duplicates > 0 });
            rows.Add(new("Unique messages", $"{split.Total:N0}"));
            rows.Add(new("Training set", $"{split.Training:N0}"));
            rows.Add(new("Test set", $"{split.Test:N0}"));
        }
    }
}
