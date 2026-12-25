using System.Data;
using Microsoft.ML;
using Microsoft.ML.Data;
using ML.Data;
using ML.DataPreparation;

namespace ML.WinForms.Operations
{
    /// <summary>
    /// stores the editable preview separately from the training and test data
    /// </summary>
    internal sealed record LoadedDataSet(
        string FilePath,
        DataTable Table,
        DataSetKind Kind,
        string LabelColumn,
        IDataView TrainingData,
        IDataView TestData,
        IReadOnlyList<BinaryFeatureStatistics>? BinaryFeatures = null,
        TextualClassStatistics? TextualDistribution = null)
    {
        // preview edit changes the chart but leaves the original training task intact
        internal bool IsSms { get; } = TextualDistribution?.Sms != null;
        internal bool PreviewEdited { get; init; }
        internal BinaryFeatureColumns? BinaryInputs { get; init; }
        internal DataSetChecks Checks { get; init; } = new();

        /// <summary>
        /// recalculates the dataset chart from the edited rows
        /// </summary>
        internal LoadedDataSet RefreshPreview()
        {
            using var rows = Table.DefaultView.ToTable();
            if (rows.Rows.Count == 0)
                throw new InvalidOperationException("The preview has no rows.");

            return BinaryFeatures != null
                ? this with
                {
                    PreviewEdited = true,
                    BinaryFeatures = BinaryFeatureStatistics.Calculate(rows, LabelColumn, BinaryInputs)
                }
                : this with
                {
                    PreviewEdited = true,
                    TextualDistribution = TextualClassStatistics.Calculate(rows, LabelColumn)
                };
        }
    }

    /// <summary>
    /// reads the CSV and prepares model inputs before binding the preview grid
    /// </summary>
    internal static class DataSetLoader
    {
        internal static LoadedDataSet Load(string path, bool includeIdentifiers, CancellationToken token)
        {
            path = Path.GetFullPath(path);
            var table = new CsvDataTableReader().LoadData(path, token);
            try
            {
                return Prepare(path, table, includeIdentifiers, token);
            }
            catch
            {
                table.Dispose();
                throw;
            }
        }

        private static LoadedDataSet Prepare(string path, DataTable table, bool includeIdentifiers, CancellationToken token)
        {
            var (kind, labelColumn) = DataSetDetector.Detect(table, token);
            token.ThrowIfCancellationRequested();
            string label = labelColumn.ColumnName;
            var context = new MLContext(seed: 42);
            LoadedDataSet dataSet;
            if (kind == DataSetKind.Binary)
            {
                // use the same label for training and the chart when several columns are binary
                var inputs = new BinaryFeatureColumns(table, labelColumn, includeIdentifiers, token);
                if (inputs.Features.Count == 0)
                    throw new InvalidDataException(inputs.NoFeaturesMessage);

                var (train, test) = new BinaryDataPreparation().PrepareData(context, labelColumn, inputs, token);
                token.ThrowIfCancellationRequested();
                var features = BinaryFeatureStatistics.Calculate(table, label, inputs, token);
                var empty = features.FirstOrDefault(feature => feature.Groups.All(group => group.Count == 0));
                if (empty != null)
                    throw new InvalidDataException(
                        $"'{empty.Name}' contains no observed measurements. Check its values before training.");

                dataSet = new LoadedDataSet(path, table, kind, label, train, test, BinaryFeatures: features)
                {
                    BinaryInputs = inputs,
                    Checks = DataSetChecks.Binary(table, labelColumn, inputs, token)
                };
            }
            else
            {
                var (train, test) = new TextualDataPreparation().PrepareData(context, table, token: token);
                token.ThrowIfCancellationRequested();
                TextualDataPreparation.ValidateSplit(context, train, test);
                token.ThrowIfCancellationRequested();
                var distribution = TextualClassStatistics.Calculate(table, label, token);
                if (distribution.Sms is { } sms)
                {
                    distribution = distribution with
                    {
                        Sms = sms.WithSplit(train.GetColumn<string>("Label"), test.GetColumn<string>("Label"), token)
                    };
                }
                dataSet = new LoadedDataSet(path, table, kind, label, train, test, TextualDistribution: distribution)
                {
                    Checks = DataSetChecks.Textual(table, token)
                };
            }

            // allow grid edits only after preparing the independent training and test data
            foreach (DataColumn column in table.Columns)
                column.ReadOnly = false;

            // build the row index before binding the grid on the UI thread
            _ = table.DefaultView.Count;
            token.ThrowIfCancellationRequested();
            return dataSet;
        }
    }
}
