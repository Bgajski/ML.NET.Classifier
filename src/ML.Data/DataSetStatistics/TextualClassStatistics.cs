using System.Data;
using System.Globalization;

namespace ML.Data
{
    /// <summary>
    /// stores the preview counts for the pie chart
    /// </summary>
    public sealed record TextualClassStatistics(
        string ColumnName,
        int Total,
        TextualSmsStatistics? Sms,
        IReadOnlyDictionary<string, int> Categories)
    {
        /// <summary>
        /// uses the SMS comparison for ham and spam and counts other labels by category
        /// </summary>
        public static TextualClassStatistics Calculate(
            DataTable table,
            string columnName,
            CancellationToken token = default)
        {
            var sms = TextualSmsStatistics.Calculate(table, columnName, token);
            var categories = new Dictionary<string, int>();

            if (sms is null)
            {
                foreach (DataRow row in table.Rows)
                {
                    token.ThrowIfCancellationRequested();
                    // normalize labels in the same way as the training data
                    string label = row[columnName]?.ToString()?.Trim().ToLowerInvariant() ?? string.Empty;
                    if (label.Length == 0)
                        label = "Unknown";
                    categories[label] = categories.GetValueOrDefault(label) + 1;
                }
            }

            return new(columnName, table.Rows.Count, sms, categories);
        }
    }

    /// <summary>
    /// counts ham and spam before duplicate messages are removed for training
    /// </summary>
    public sealed record TextualSmsStatistics(TextualSmsStatistics.Group Ham, TextualSmsStatistics.Group Spam)
    {
        /// <summary>
        /// stores the row count and average length of nonblank messages
        /// </summary>
        public sealed record Group(int Count, double? AverageLength)
        {
            public int Blanks { get; init; }
            public ClassSplit? Split { get; init; }

            // only the original CSV has a prepared split. Preview edits recalculate the pie alone
            public Group WithSplit(int training, int test) =>
                this with { Split = new(training, test, Count - Blanks - training - test) };
        }

        public sealed record ClassSplit(int Training, int Test, int Duplicates)
        {
            public int Total => Training + Test;
        }

        public int Total => Ham.Count + Spam.Count;

        // count original labels before balancing. Template groups can change the split proportions.
        public TextualSmsStatistics WithSplit(
            IEnumerable<string> trainingLabels, IEnumerable<string> testLabels, CancellationToken token = default)
        {
            var training = CountLabels(trainingLabels);
            var test = CountLabels(testLabels);
            return new(Ham.WithSplit(training.Ham, test.Ham), Spam.WithSplit(training.Spam, test.Spam));

            (int Ham, int Spam) CountLabels(IEnumerable<string> labels)
            {
                int ham = 0, spam = 0;
                foreach (string label in labels)
                {
                    token.ThrowIfCancellationRequested();
                    if (label == "ham") ham++;
                    else if (label == "spam") spam++;
                    else throw new ArgumentException("Expected ham or spam in the message split.");
                }
                return (ham, spam);
            }
        }

        /// <summary>
        /// counts ham and spam and returns null for other labels
        /// </summary>
        public static TextualSmsStatistics? Calculate(
            DataTable table,
            string labelColumn,
            CancellationToken token = default)
        {
            var label = table.Columns[labelColumn]
                ?? throw new ArgumentException("Missing label column.", nameof(labelColumn));

            // read the message length only when the label and text occupy the first two columns
            bool hasText = label.Ordinal == 0
                && table.Columns.Count >= 2
                && table.Columns[1].DataType == typeof(string);
            var ham = new Accumulator();
            var spam = new Accumulator();

            foreach (DataRow row in table.Rows)
            {
                token.ThrowIfCancellationRequested();
                string? name = row[label].ToString()?.Trim();
                Accumulator group;

                if (string.Equals(name, "ham", StringComparison.OrdinalIgnoreCase))
                    group = ham;
                else if (string.Equals(name, "spam", StringComparison.OrdinalIgnoreCase))
                    group = spam;
                else
                    return null;

                group.Add(hasText ? row[1] as string : null);
            }

            return ham.Count == 0 || spam.Count == 0 ? null : new(ham.Result(), spam.Result());
        }

        private sealed class Accumulator
        {
            private int _measuredMessages;
            private long _characters;

            public int Count { get; private set; }

            public void Add(string? text)
            {
                Count++;
                if (string.IsNullOrWhiteSpace(text))
                    return;

                _measuredMessages++;
                // count a letter with a combining accent or an emoji as one visible character
                _characters += new StringInfo(text.Trim()).LengthInTextElements;
            }

            public Group Result() =>
                new(Count, _measuredMessages == 0 ? null : (double)_characters / _measuredMessages)
                {
                    Blanks = Count - _measuredMessages
                };
        }
    }
}
