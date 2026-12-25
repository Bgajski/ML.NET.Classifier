using System.Data;
using System.Globalization;

namespace ML.Data
{
    /// <summary>
    /// summarizes each numeric feature by class in the CSV preview
    /// </summary>
    public sealed record BinaryFeatureStatistics(
        string Name,
        double MaximumMagnitude,
        bool HasNegativeValues,
        IReadOnlyList<BinaryFeatureGroup> Groups)
    {
        /// <summary>
        /// groups measurements by outcome and counts missing or invalid values separately
        /// </summary>
        public static IReadOnlyList<BinaryFeatureStatistics> Calculate(
            DataTable table,
            string outcomeColumn,
            BinaryFeatureColumns? inputs = null,
            CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(table);
            var label = table.Columns[outcomeColumn]
                ?? throw new ArgumentException("The outcome column is missing.", nameof(outcomeColumn));

            // preserve the order of the class labels in the CSV
            var classes = table.AsEnumerable()
                .GroupBy(row => Convert.ToString(row[label], CultureInfo.InvariantCulture)?.Trim(),
                    StringComparer.OrdinalIgnoreCase)
                .ToArray();

            if (classes.Length != 2 || classes.Any(group => string.IsNullOrEmpty(group.Key)))
                throw new InvalidOperationException("The chart requires two distinct, nonempty outcomes.");

            var features = new List<BinaryFeatureStatistics>();
            inputs ??= new BinaryFeatureColumns(table, label, token: token);
            foreach (int index in inputs.Features)
            {
                token.ThrowIfCancellationRequested();
                var column = table.Columns[index];

                // use the same maximum absolute value for both classes
                bool excludeZero = inputs.MissingZeros.Contains(column.Ordinal);
                double maximumMagnitude = 0;
                bool hasNegativeValues = false;
                var groups = new List<BinaryFeatureGroup>();

                foreach (var group in classes)
                {
                    double total = 0;
                    int count = 0;
                    int omitted = 0;

                    foreach (var row in group)
                    {
                        token.ThrowIfCancellationRequested();

                        // read decimal points consistently across regional settings
                        // reject grouping separators to avoid reading a decimal comma as thousands
                        string? text = Convert.ToString(row[column], CultureInfo.InvariantCulture);
                        bool parsed = double.TryParse(
                            text, NumberStyles.Float, CultureInfo.InvariantCulture, out double value);

                        if (!parsed || !double.IsFinite(value) || (excludeZero && value == 0))
                        {
                            omitted++;
                            continue;
                        }

                        total += value;
                        count++;
                        maximumMagnitude = Math.Max(maximumMagnitude, Math.Abs(value));
                        hasNegativeValues |= value < 0;
                    }

                    groups.Add(new BinaryFeatureGroup(group.Key!, count, omitted, total));
                }

                features.Add(new BinaryFeatureStatistics(
                    column.ColumnName, maximumMagnitude, hasNegativeValues, groups));
            }

            if (features.Count == 0)
                throw new InvalidOperationException("The chart needs at least one numeric feature.");

            return features;
        }

        /// <summary>
        /// divides the class mean by the largest absolute value across both classes
        /// returns zero for an all-zero feature
        /// </summary>
        public double? ScaledMean(int groupIndex)
        {
            if (Groups[groupIndex].Mean is not double mean)
                return null;

            return MaximumMagnitude > 0 ? mean / MaximumMagnitude : 0;
        }
    }

    /// <summary>
    /// stores the total and the valid and excluded counts for one class
    /// </summary>
    public sealed record BinaryFeatureGroup(string Outcome, int Count, int Omitted, double Total)
    {
        /// <summary>
        /// returns null when the class has no valid measurements
        /// </summary>
        public double? Mean => Count == 0 ? null : Total / Count;
    }
}
