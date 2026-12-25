using Microsoft.ML;
using Microsoft.ML.Data;

namespace ML.DataPreparation
{
    /// <summary>
    /// divides the development set into five folds with both classes in each fold
    /// uses each row for validation once
    /// </summary>
    public static class StratifiedValidationFolds
    {
        public const int Count = 5;

        // keep the original reverse shuffle order so a given seed reproduces the same holdout rows
        internal static void ShuffleInPlace<T>(IList<T> items, Random random)
        {
            for (int i = items.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (items[i], items[j]) = (items[j], items[i]);
            }
        }

        public sealed record Fold(IDataView Training, IDataView Validation);

        /// <summary>
        /// preserves the feature vector length across numeric folds
        /// </summary>
        public static IEnumerable<Fold> Binary(MLContext context, IDataView data, CancellationToken token)
        {
            if (data.Schema["Features"].Type is not VectorDataViewType { Size: > 0 } featureType)
                throw new ArgumentException("Features must be a vector of known size.");

            var schema = BinaryDataRow.CreateSchema(featureType);
            var rows = context.Data.CreateEnumerable<BinaryDataRow>(data, reuseRowObject: false).ToArray();

            return Split(rows, row => row.Label, subset => context.Data.LoadFromEnumerable(subset, schema), token);
        }

        /// <summary>
        /// splits messages before building the vocabulary or balancing the classes
        /// </summary>
        public static IEnumerable<Fold> Textual(MLContext context, IDataView data, CancellationToken token)
        {
            var rows = context.Data.CreateEnumerable<TextualDataRow>(data, reuseRowObject: false).ToArray();
            if (rows.Select(row => row.Label).ToHashSet(StringComparer.Ordinal).SetEquals(["ham", "spam"]))
                return TextualSmsFolds(context, rows, token);

            return Split(rows, row => row.Label, subset => context.Data.LoadFromEnumerable(subset), token);
        }

        private static IEnumerable<Fold> TextualSmsFolds(MLContext context, TextualDataRow[] rows, CancellationToken token)
        {
            foreach (var validation in TextualSmsTemplateGroups.Folds(rows, Count, token))
            {
                token.ThrowIfCancellationRequested();
                // keep all variants of a validation message out of the training fold
                var heldOut = validation.ToHashSet();
                var training = rows.Where(row => !heldOut.Contains(row)).ToArray();
                yield return new Fold(context.Data.LoadFromEnumerable(training),
                    context.Data.LoadFromEnumerable(validation));
            }
        }

        private static IEnumerable<Fold> Split<TRow, TLabel>(
            TRow[] rows,
            Func<TRow, TLabel> getLabel,
            Func<TRow[], IDataView> toView,
            CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            var classes = Enumerable.Range(0, rows.Length)
                .GroupBy(index => getLabel(rows[index]))
                .ToArray();

            // skip cross-validation when either class cannot appear in every fold
            if (classes.Length != 2 || classes.Any(group => group.Count() < Count))
                yield break;

            // shuffle each class separately and distribute the rows evenly
            var random = new Random(42);
            var foldByRow = new int[rows.Length];
            foreach (var group in classes)
            {
                token.ThrowIfCancellationRequested();
                var indices = group.ToArray();
                random.Shuffle(indices);

                for (int i = 0; i < indices.Length; i++)
                    foldByRow[indices[i]] = i % Count;
            }

            // preserve the input order within each subset
            for (int foldIndex = 0; foldIndex < Count; foldIndex++)
            {
                token.ThrowIfCancellationRequested();
                var training = rows.Where((_, index) => foldByRow[index] != foldIndex).ToArray();
                var validation = rows.Where((_, index) => foldByRow[index] == foldIndex).ToArray();
                yield return new Fold(toView(training), toView(validation));
            }
        }
    }
}
