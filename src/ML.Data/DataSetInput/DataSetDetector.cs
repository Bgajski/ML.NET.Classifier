using System.Data;
using System.Globalization;

namespace ML.Data
{
    public enum DataSetKind
    {
        Binary,
        Textual
    }

    /// <summary>
    /// checks CSV labels and input values before preparing the dataset
    /// </summary>
    public static class DataSetDetector
    {
        private static readonly HashSet<string> TargetNames = new(StringComparer.OrdinalIgnoreCase)
        {
            "Label", "Outcome", "Class", "Target", "Y"
        };

        private static readonly HashSet<string> MessageNames = new(StringComparer.OrdinalIgnoreCase)
        {
            "Text", "Message", "SMS", "Body", "Content", "Review", "Comment"
        };

        /// <summary>
        /// returns the classification type and target column for a valid CSV
        /// </summary>
        public static (DataSetKind Kind, DataColumn LabelColumn) Detect(
            DataTable table, CancellationToken token = default)
        {
            token.ThrowIfCancellationRequested();
            if (table == null || table.Rows.Count == 0 || table.Columns.Count < 2)
                throw new InvalidDataException("Use a CSV with a header, a target column and at least one input column.");

            var columns = table.Columns.Cast<DataColumn>();
            var named = columns.Where(column => TargetNames.Contains(column.ColumnName.Trim())).ToArray();
            if (named.Length > 1)
                throw new InvalidDataException($"Both '{named[0].ColumnName}' and '{named[1].ColumnName}' are target names. " +
                    "Keep only one target name and rename the other columns.");

            // read messages from the first two columns only when no later column names the target
            var target = named.SingleOrDefault();
            if ((target == null || target.Ordinal == 0) && HasMessages(table, token))
            {
                if (!HasTextualLabels(table.Columns[0], token))
                    throw new InvalidDataException($"Text classification requires 2 to 10 classes in '{table.Columns[0].ColumnName}'.");

                return (DataSetKind.Textual, table.Columns[0]);
            }

            if (target == null)
            {
                var candidates = columns.Where(column => BinaryTargetError(column, token) == null).Take(2).ToArray();
                if (candidates.Length == 0)
                    throw new InvalidDataException("Use a binary target with 0 and 1 or True and False. " +
                        "For text classification, put the label first and the message second, with headers Label,Text.");

                if (candidates.Length > 1)
                    throw new InvalidDataException($"Both '{candidates[0].ColumnName}' and '{candidates[1].ColumnName}' could be " +
                        "the binary target. Rename the intended target to 'Label'.");

                target = candidates[0];
            }
            else if (BinaryTargetError(target, token) is string error)
            {
                throw new InvalidDataException(error);
            }

            foreach (DataColumn column in table.Columns)
            {
                if (column == target)
                    continue;

                for (int i = 0; i < table.Rows.Count; i++)
                {
                    token.ThrowIfCancellationRequested();
                    string value = Field(table.Rows[i], column);
                    if (!float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float number) ||
                        !float.IsFinite(number))
                    {
                        if (BinaryFeatureColumns.HasIdentifierName(column))
                            throw new InvalidDataException(InvalidValue(column, i, value) +
                                " For a row identifier, use unique integers or remove the ID column.");

                        string hint = target.Ordinal == 0 && column.Ordinal == 1
                            ? " If the column contains messages, name it 'Text'."
                            : string.Empty;
                        throw new InvalidDataException($"Binary classification with target '{target.ColumnName}' requires numeric inputs. " +
                            $"{InvalidValue(column, i, value)} Enter a finite number using a decimal point." + hint);
                    }
                }
            }

            return (DataSetKind.Binary, target);
        }

        /// <summary>
        /// checks that all rows use the same binary format and both classes occur
        /// </summary>
        private static string? BinaryTargetError(DataColumn column, CancellationToken token)
        {
            bool? numericLabels = null;
            bool hasPositive = false;
            bool hasNegative = false;
            var rows = column.Table!.Rows;

            for (int i = 0; i < rows.Count; i++)
            {
                token.ThrowIfCancellationRequested();
                string value = Field(rows[i], column);
                bool numeric = value is "0" or "1";
                bool positive = value == "1";
                numericLabels ??= numeric;

                if (numericLabels != numeric || (!numeric && !bool.TryParse(value, out positive)))
                    return $"Invalid binary target. {InvalidValue(column, i, value)} " +
                        "Use 0 and 1 or True and False throughout.";

                hasPositive |= positive;
                hasNegative |= !positive;
            }

            return hasPositive && hasNegative
                ? null
                : $"Binary target '{column.ColumnName}' needs both classes. Use 0 and 1 or True and False.";
        }

        private static bool HasMessages(DataTable table, CancellationToken token)
        {
            var label = table.Columns[0];
            var message = table.Columns[1];
            if (message.DataType != typeof(string))
                return false;

            // allow numeric labels when the second column explicitly names the message field
            if (MessageNames.Contains(message.ColumnName.Trim()) ||
                (label.ColumnName.Equals("v1", StringComparison.OrdinalIgnoreCase) &&
                 message.ColumnName.Equals("v2", StringComparison.OrdinalIgnoreCase)))
                return true;

            // require a two-column table when inferring text from the values
            if (table.Columns.Count != 2)
                return false;

            bool textMessage = false;
            foreach (DataRow row in table.Rows)
            {
                token.ThrowIfCancellationRequested();
                string value = Field(row, label);
                if (value.Length > 0 && !IsText(value))
                    return false;

                textMessage |= IsText(Field(row, message));
            }

            return textMessage;
        }

        private static bool IsText(string value) =>
            value.Length > 0 && !double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out _) &&
            !bool.TryParse(value, out _);

        private static bool HasTextualLabels(DataColumn column, CancellationToken token)
        {
            var classes = new HashSet<string>(StringComparer.Ordinal);
            foreach (DataRow row in column.Table!.Rows)
            {
                token.ThrowIfCancellationRequested();
                string label = Field(row, column);
                if (label.Length > 0)
                    classes.Add(label.ToLowerInvariant());

                if (classes.Count > 10)
                    return false;
            }

            return classes.Count >= 2;
        }

        private static string Field(DataRow row, DataColumn column) =>
            Convert.ToString(row[column], CultureInfo.InvariantCulture)?.Trim() ?? string.Empty;

        private static string InvalidValue(DataColumn column, int index, string value)
        {
            string entry = value.Length > 40 ? value[..40] + "…" : value;
            string description = entry.Length == 0 ? "an empty field" : $"'{entry.ReplaceLineEndings(" ")}'";
            return $"Column '{column.ColumnName}' has {description} in data row {index + 1}.";
        }
    }
}
