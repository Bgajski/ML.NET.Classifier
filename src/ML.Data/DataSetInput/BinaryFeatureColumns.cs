using System.Data;
using System.Globalization;

namespace ML.Data
{
    /// <summary>
    /// selects the numeric inputs in the same order for training and display
    /// </summary>
    public sealed class BinaryFeatureColumns
    {
        private static readonly HashSet<string> IdentifierNames = new(StringComparer.OrdinalIgnoreCase)
        {
            "Id", "RowId", "RecordId", "PatientId", "CaseId", "SampleId"
        };

        public IReadOnlyList<int> Features { get; }
        public IReadOnlySet<int> Identifiers { get; }
        public IReadOnlyList<int> TargetCopies { get; }
        public string NoFeaturesMessage => TargetCopies.Count > 0
            ? "No usable features remain after excluding copies of the target and its inverse. Add an independent measurement."
            : "Only identifiers remain. Add a measurement or rename the intended feature.";
        public IReadOnlySet<int> MissingZeros { get; }
        public bool IncludeIdentifiers { get; }

        public BinaryFeatureColumns(DataTable table, DataColumn target,
            bool includeIdentifiers = false, CancellationToken token = default)
        {
            token.ThrowIfCancellationRequested();
            IncludeIdentifiers = includeIdentifiers;
            Identifiers = FindIdentifiers(table, target, token);
            var features = new List<int>();
            var copies = new List<int>();
            foreach (DataColumn column in table.Columns)
            {
                if (column == target || (!includeIdentifiers && Identifiers.Contains(column.Ordinal)))
                    continue;

                // exclude exact copies in either direction before creating any training or test vectors
                if (CopiesTarget(table, column, target, token))
                    copies.Add(column.Ordinal);
                else
                    features.Add(column.Ordinal);
            }
            Features = features;
            TargetCopies = copies;
            MissingZeros = BinaryDiabetesMeasurements.MissingZeroColumns(table, target, Identifiers);
            if (copies.Count > 0 && MissingZeros.Count == 0)
                MissingZeros = BinaryDiabetesMeasurements.MissingZeroColumns(table, target, Identifiers.Concat(copies).ToHashSet());
        }

        private static bool CopiesTarget(DataTable table, DataColumn column, DataColumn target, CancellationToken token)
        {
            bool? same = null;
            foreach (DataRow row in table.Rows)
            {
                token.ThrowIfCancellationRequested();
                if (!float.TryParse(row[column].ToString(), NumberStyles.Float, CultureInfo.InvariantCulture,
                        out float value) || value is not (0 or 1))
                    return false;

                string? label = row[target].ToString()?.Trim();
                bool positive = label == "1" || string.Equals(label, "True", StringComparison.OrdinalIgnoreCase);
                bool matches = (value == 1) == positive;
                same ??= matches;
                if (matches != same)
                    return false;
            }
            return same.HasValue;
        }

        internal static bool HasIdentifierName(DataColumn column) =>
            IdentifierNames.Contains(column.ColumnName.Replace(" ", "").Replace("_", "").Replace("-", ""));

        // require both a recognized ID name and unique integer values
        // use decimal to distinguish consecutive large IDs
        internal static HashSet<int> FindIdentifiers(DataTable table, DataColumn target, CancellationToken token)
        {
            var identifiers = new HashSet<int>();
            foreach (DataColumn column in table.Columns)
            {
                if (column == target || !HasIdentifierName(column))
                    continue;

                var values = new HashSet<decimal>();
                foreach (DataRow row in table.Rows)
                {
                    token.ThrowIfCancellationRequested();
                    if (!decimal.TryParse(row[column].ToString(), NumberStyles.Float, CultureInfo.InvariantCulture,
                        out decimal value) || decimal.Truncate(value) != value || !values.Add(value))
                        break;
                }

                if (values.Count > 1 && values.Count == table.Rows.Count)
                    identifiers.Add(column.Ordinal);
            }
            return identifiers;
        }
    }

    /// <summary>
    /// recognizes the diabetes dataset by its columns
    /// keeps zero as a valid pregnancy count and outcome
    /// </summary>
    public static class BinaryDiabetesMeasurements
    {
        private static readonly HashSet<string> Measurements = new(StringComparer.OrdinalIgnoreCase)
        {
            "Glucose", "BloodPressure", "SkinThickness", "Insulin", "BMI"
        };

        private static readonly HashSet<string> Header = new(Measurements, StringComparer.OrdinalIgnoreCase)
        {
            "Pregnancies", "DiabetesPedigreeFunction", "Age", "Outcome"
        };

        internal static bool HasAdditionalFeatures(DataTable table, DataColumn label, BinaryFeatureColumns inputs) =>
            inputs.MissingZeros.Count == 0 &&
            label.ColumnName.Trim().Equals("Outcome", StringComparison.OrdinalIgnoreCase) &&
            Header.IsSubsetOf(table.Columns.Cast<DataColumn>().Select(column => column.ColumnName.Trim()));

        public static HashSet<int> MissingZeroColumns(DataTable table, DataColumn label) =>
            MissingZeroColumns(table, label, BinaryFeatureColumns.FindIdentifiers(table, label, CancellationToken.None));

        // ignore verified IDs when matching the measurement columns
        internal static HashSet<int> MissingZeroColumns(DataTable table, DataColumn label, IReadOnlySet<int> identifiers)
        {
            var columns = table.Columns.Cast<DataColumn>().Where(column => !identifiers.Contains(column.Ordinal));
            if (!label.ColumnName.Trim().Equals("Outcome", StringComparison.OrdinalIgnoreCase) ||
                table.Columns.Count - identifiers.Count != Header.Count ||
                !Header.SetEquals(columns.Select(column => column.ColumnName.Trim())))
                return [];

            return columns.Where(column => Measurements.Contains(column.ColumnName.Trim()))
                .Select(column => column.Ordinal)
                .ToHashSet();
        }
    }
}
