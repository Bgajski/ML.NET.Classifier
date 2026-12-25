using System.Data;
using Microsoft.ML;
using ML.Data;

namespace ML.DataPreparation
{
    /// <summary>
    /// prepares labeled messages and creates a reproducible training and test split
    /// </summary>
    public class TextualDataPreparation
    {
        /// <summary>
        /// includes all message classes in the CSV
        /// </summary>
        public (IDataView TrainingData, IDataView TestData) PrepareData(
            MLContext mlContext,
            string filePath,
            CancellationToken token = default)
        {
            using var table = new CsvDataTableReader().LoadData(filePath, token);
            return PrepareData(mlContext, table, token: token);
        }

        /// <summary>
        /// reads labels and messages from the first two columns of the parsed table
        /// </summary>
        public (IDataView TrainingData, IDataView TestData) PrepareData(
            MLContext mlContext,
            DataTable table,
            string[]? labelsToKeep = null,
            CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(mlContext);
            token.ThrowIfCancellationRequested();
            if (table.Columns.Count < 2)
                throw new ArgumentException("Text CSV requires a label column followed by a text column.");

            var rows = new List<TextualDataRow>();
            foreach (DataRow row in table.Rows)
            {
                token.ThrowIfCancellationRequested();
                string label = (row[0].ToString() ?? "").Trim().ToLowerInvariant();
                string text = (row[1].ToString() ?? "").Trim();
                if (label.Length == 0 || text.Length == 0)
                    continue;

                if (labelsToKeep?.Length > 0 && !labelsToKeep.Contains(label, StringComparer.OrdinalIgnoreCase))
                    continue;

                rows.Add(new TextualDataRow { Label = label, Text = text });
            }

            // check conflicting labels before keeping one copy of each message
            var groups = rows
                .GroupBy(r => r.Text, StringComparer.Ordinal)
                .ToArray();

            if (groups.Any(g => g
                .Select(r => r.Label)
                .Distinct(StringComparer.Ordinal)
                .Count() > 1))
            {
                throw new ArgumentException(
                    "The same message has conflicting labels. Correct the CSV before training");
            }

            rows = groups.Select(g => g.First()).ToList();

            // sort before shuffling so the split is independent of CSV row order
            var classes = rows
                .GroupBy(r => r.Label)
                .OrderBy(g => g.Key, StringComparer.Ordinal)
                .ToArray();

            if (classes.Length < 2 || classes.Any(g => g.Count() < 2))
            {
                throw new ArgumentException(
                    "Text classification requires at least two distinct messages per class and at least two classes");
            }

            var random = new Random(42);
            var train = new List<TextualDataRow>();
            var test = new List<TextualDataRow>();

            if (classes.Length == 2 && classes[0].Key == "ham" && classes[1].Key == "spam")
            {
                (train, test) = TextualSmsTemplateGroups.Holdout(rows, token);
            }
            else
            {
                foreach (var group in classes)
                {
                    token.ThrowIfCancellationRequested();
                    var items = group
                        .OrderBy(r => r.Text, StringComparer.Ordinal)
                        .ToList();

                    StratifiedValidationFolds.ShuffleInPlace(items, random);

                    int testCount = Math.Clamp(
                        (int)Math.Round(items.Count * 0.2),
                        1,
                        items.Count - 1);

                    test.AddRange(items.Take(testCount));
                    train.AddRange(items.Skip(testCount));
                }
            }

            token.ThrowIfCancellationRequested();
            StratifiedValidationFolds.ShuffleInPlace(train, random);
            StratifiedValidationFolds.ShuffleInPlace(test, random);

            // keep the original class frequencies until training
            return (
                mlContext.Data.LoadFromEnumerable(train),
                mlContext.Data.LoadFromEnumerable(test));
        }

        /// <summary>
        /// checks for conflicting labels and overlap between training and test messages
        /// </summary>
        public static IReadOnlySet<string> ValidateSplit(
            MLContext context,
            IDataView trainingData,
            IDataView testData)
        {
            var train = context.Data
                .CreateEnumerable<TextualDataRow>(trainingData, false)
                .ToArray();

            var test = context.Data
                .CreateEnumerable<TextualDataRow>(testData, false)
                .ToArray();

            if (train.Length == 0 || test.Length == 0)
            {
                throw new ArgumentException(
                    "Training and test sets must both contain messages");
            }

            var trainLabels = train
                .Select(r => r.Label)
                .ToHashSet(StringComparer.Ordinal);

            var testLabels = test
                .Select(r => r.Label)
                .ToHashSet(StringComparer.Ordinal);

            if (trainLabels.Count < 2 || !trainLabels.SetEquals(testLabels))
            {
                throw new ArgumentException(
                    "Training and test sets must contain the same classes, with at least two classes");
            }

            if (train.Concat(test)
                .GroupBy(r => r.Text, StringComparer.Ordinal)
                .Any(g => g
                    .Select(r => r.Label)
                    .Distinct(StringComparer.Ordinal)
                    .Count() > 1))
            {
                throw new ArgumentException(
                    "The same message has conflicting labels");
            }

            if (train.Select(r => r.Text)
                .Intersect(
                    test.Select(r => r.Text),
                    StringComparer.Ordinal)
                .Any())
            {
                throw new ArgumentException(
                    "Training and test sets contain overlapping messages");
            }

            if (trainLabels.SetEquals(["ham", "spam"]) &&
                train.Select(row => TextualSmsTemplateGroups.TemplateKey(row.Text))
                    .Intersect(test.Select(row => TextualSmsTemplateGroups.TemplateKey(row.Text)), StringComparer.Ordinal).Any())
                throw new ArgumentException("Training and test sets contain overlapping SMS templates.");

            return trainLabels;
        }

        /// <summary>
        /// repeats training messages until every class matches the largest class
        /// </summary>
        public IDataView BalanceData(
            MLContext mlContext,
            IDataView trainSet)
        {
            var groups = mlContext.Data
                .CreateEnumerable<TextualDataRow>(trainSet, false)
                .GroupBy(r => r.Label)
                .Select(g => g.ToArray())
                .ToArray();

            if (groups.Length == 0)
                throw new ArgumentException("Training data is empty.");

            int count = groups.Max(g => g.Length);

            var rows = groups
                .SelectMany(g => Enumerable
                    .Range(0, count)
                    .Select(i => g[i % g.Length]))
                .ToList();

            StratifiedValidationFolds.ShuffleInPlace(rows, new Random(42));

            return mlContext.Data.LoadFromEnumerable(rows);
        }
    }

    /// <summary>
    /// stores the original label and message before feature extraction
    /// </summary>
    public sealed class TextualDataRow
    {
        public string Label { get; set; } = "";
        public string Text { get; set; } = "";
    }
}
