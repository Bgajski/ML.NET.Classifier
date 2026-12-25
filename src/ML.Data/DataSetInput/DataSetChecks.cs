using System.Data;
using System.Globalization;
using System.Text;

namespace ML.Data
{
    /// <summary>
    /// summarizes the original CSV before any changes to the preview
    /// </summary>
    public sealed record DataSetChecks
    {
        public int Duplicates { get; private init; }
        public int MissingMeasurements { get; private init; }
        public int MissingRows { get; private init; }
        public IReadOnlyList<int> EmptyTextColumns { get; private init; } = [];
        public int ExtraFields { get; private init; }
        public int UnexpectedValues { get; private init; }
        public bool ExtraDiabetesColumns { get; private init; }
        public IReadOnlyList<string> UnverifiedIdentifiers { get; private init; } = [];
        public IReadOnlyList<string> ConstantColumns { get; private init; } = [];
        public IReadOnlyList<string> TargetCopies { get; private init; } = [];

        /// <summary>
        /// checks for missing measurements, constant inputs and copies of the target
        /// counts duplicates using the selected features and the binary label
        /// </summary>
        public static DataSetChecks Binary(DataTable table, DataColumn target, BinaryFeatureColumns inputs,
            CancellationToken token = default)
        {
            var distinct = new HashSet<string>(StringComparer.Ordinal);
            var first = new float?[table.Columns.Count];
            var varying = new bool[table.Columns.Count];
            var key = new StringBuilder();
            int gaps = 0, missingRows = 0, unexpected = 0;

            foreach (DataRow row in table.Rows)
            {
                token.ThrowIfCancellationRequested();
                string? label = row[target].ToString()?.Trim();
                int expected = label == "1" || string.Equals(label, "True", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
                key.Clear().Append(expected);
                int before = gaps;
                foreach (int i in inputs.Features)
                {
                    float value = float.Parse(row[i].ToString()!, NumberStyles.Float, CultureInfo.InvariantCulture);
                    key.Append('|').Append(value == 0 ? 0f : value);
                    if (value == 0 && inputs.MissingZeros.Contains(i))
                    {
                        gaps++;
                        continue;
                    }

                    // check negative measurements and zero age only for the diabetes dataset
                    if (inputs.MissingZeros.Count != 0 && !inputs.Identifiers.Contains(i) &&
                        (value < 0 || (value == 0 && table.Columns[i].ColumnName.Trim().Equals("Age",
                            StringComparison.OrdinalIgnoreCase))))
                        unexpected++;

                    first[i] ??= value;
                    varying[i] |= first[i] != value;
                }

                if (before != gaps)
                    missingRows++;
                distinct.Add(key.ToString());
            }

            return new DataSetChecks
            {
                Duplicates = table.Rows.Count - distinct.Count,
                MissingMeasurements = gaps,
                MissingRows = missingRows,
                UnexpectedValues = unexpected,
                ExtraDiabetesColumns = BinaryDiabetesMeasurements.HasAdditionalFeatures(table, target, inputs),
                UnverifiedIdentifiers = inputs.Features
                    .Where(i => !inputs.Identifiers.Contains(i) && BinaryFeatureColumns.HasIdentifierName(table.Columns[i]))
                    .Select(i => table.Columns[i].ColumnName).ToArray(),
                ConstantColumns = inputs.Features.Where(i => first[i].HasValue && !varying[i])
                    .Select(i => table.Columns[i].ColumnName).ToArray(),
                TargetCopies = inputs.TargetCopies
                    .Select(i => table.Columns[i].ColumnName).ToArray()
            };
        }

        /// <summary>
        /// counts incomplete rows, repeated messages and rows with extra fields
        /// </summary>
        public static DataSetChecks Textual(DataTable table, CancellationToken token = default)
        {
            var messages = new HashSet<string>(StringComparer.Ordinal);
            var usedColumns = new bool[table.Columns.Count];
            int skipped = 0, extra = 0, repeated = 0;
            foreach (DataRow row in table.Rows)
            {
                token.ThrowIfCancellationRequested();
                bool hasExtraFields = false;
                for (int i = 2; i < table.Columns.Count; i++)
                {
                    if (string.IsNullOrWhiteSpace(row[i].ToString()))
                        continue;

                    usedColumns[i] = true;
                    hasExtraFields = true;
                }
                if (hasExtraFields)
                    extra++;

                string text = row[1].ToString()?.Trim() ?? "";
                if (string.IsNullOrWhiteSpace(row[0].ToString()) || text.Length == 0)
                    skipped++;
                else if (!messages.Add(text))
                    repeated++;
            }

            return new DataSetChecks
            {
                MissingRows = skipped,
                ExtraFields = extra,
                Duplicates = repeated,
                EmptyTextColumns = Enumerable.Range(2, usedColumns.Length - 2).Where(i => !usedColumns[i]).ToArray()
            };
        }
    }
}
