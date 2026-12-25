using System.Data;
using System.Globalization;
using Microsoft.ML;
using Microsoft.ML.Data;
using ML.Data;

namespace ML.DataPreparation
{
    /// <summary>
    /// prepares numeric feature vectors and splits each class into training and test rows
    /// </summary>
    public class BinaryDataPreparation
    {
        /// <summary>
        /// reads the binary target from the CSV using the same rules as the preview
        /// </summary>
        public (IDataView TrainingData, IDataView TestData) PrepareData(
            MLContext ml,
            string filePath,
            CancellationToken token = default)
        {
            using var table = new CsvDataTableReader().LoadData(filePath, token);
            var (kind, label) = DataSetDetector.Detect(table, token);
            if (kind != DataSetKind.Binary)
                throw new ArgumentException("No complete binary target column was found.", nameof(filePath));

            return PrepareData(ml, label, token: token);
        }

        /// <summary>
        /// excludes the selected label column even when other columns also contain only 0 and 1
        /// </summary>
        public (IDataView TrainingData, IDataView TestData) PrepareData(
            MLContext ml,
            DataColumn labelColumn,
            BinaryFeatureColumns? inputs = null,
            CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(ml);
            ArgumentNullException.ThrowIfNull(labelColumn);
            var table = labelColumn.Table
                ?? throw new ArgumentException("The selected target has no source table.", nameof(labelColumn));

            if (table.Columns.Count < 2)
                throw new ArgumentException("The dataset must contain at least one feature column.");

            // reuse the parsed table so the preview and split refer to the same records
            inputs ??= new BinaryFeatureColumns(table, labelColumn, token: token);
            var features = inputs.Features.Select(index => table.Columns[index]).ToArray();
            if (features.Length == 0)
                throw new ArgumentException(inputs.NoFeaturesMessage);
            var rows = new List<BinaryDataRow>(table.Rows.Count);
            foreach (DataRow row in table.Rows)
            {
                token.ThrowIfCancellationRequested();
                string? label = row[labelColumn].ToString()?.Trim();
                bool positive = label switch
                {
                    "0" => false,
                    "1" => true,
                    _ when bool.TryParse(label, out bool value) => value,
                    _ => throw new ArgumentException($"Invalid target in record {rows.Count + 1}.")
                };

                var values = new float[features.Length];
                for (int i = 0; i < features.Length; i++)
                {
                    var column = features[i];
                    if (!float.TryParse(row[column].ToString(), NumberStyles.Float,
                        CultureInfo.InvariantCulture, out float value) || !float.IsFinite(value))
                        throw new ArgumentException($"Invalid number in '{column.ColumnName}', record {rows.Count + 1}.");

                    // mark missing measurements with NaN until the training medians are available
                    values[i] = value == 0 && inputs.MissingZeros.Contains(column.Ordinal) ? float.NaN : value;
                }

                rows.Add(new BinaryDataRow { Label = positive, Features = values });
            }

            var schema = BinaryDataRow.CreateSchema(new VectorDataViewType(NumberDataViewType.Single, features.Length));
            var featureData = ml.Data.LoadFromEnumerable(rows, schema);

            // defer scaling and weighting until the training fold is known
            return SplitBinaryData(
                ml,
                featureData,
                testFraction: 0.2,
                seed: 42,
                stage: $"Loaded column '{labelColumn.ColumnName}'",
                minimumTrainPerClass: 3,
                token: token);
        }

        /// <summary>
        /// splits each class separately and checks the minimum size of both subsets
        /// </summary>
        public static (IDataView TrainSet, IDataView TestSet) SplitBinaryData(
            MLContext ml,
            IDataView data,
            double testFraction,
            int seed,
            string stage,
            int minimumTrainPerClass = 1,
            int minimumTestPerClass = 1,
            CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(ml);
            ArgumentNullException.ThrowIfNull(data);

            if (testFraction <= 0 || testFraction >= 1 || double.IsNaN(testFraction))
            {
                throw new ArgumentOutOfRangeException(nameof(testFraction));
            }

            if (minimumTrainPerClass < 1 || minimumTestPerClass < 1)
            {
                throw new ArgumentException(
                    "Each partition must retain at least one row per class");
            }

            token.ThrowIfCancellationRequested();
            var rows = new List<BinaryDataRow>();
            foreach (var row in ml.Data.CreateEnumerable<BinaryDataRow>(data, reuseRowObject: false))
            {
                token.ThrowIfCancellationRequested();
                rows.Add(row);
            }
            var positives = rows.Where(row => row.Label).ToList();
            var negatives = rows.Where(row => !row.Label).ToList();
            int required = minimumTrainPerClass + minimumTestPerClass;

            if (positives.Count < required || negatives.Count < required)
            {
                throw new ArgumentException(
                    $"{stage}: {rows.Count} rows, " +
                    $"positive labels: {positives.Count}, " +
                    $"negative labels: {negatives.Count}. " +
                    $"At least {required} rows of each class " +
                    "are needed for this split. " +
                    "Check the target column and the CSV data");
            }

            // keep the class order fixed so the same seed gives the same split
            var random = new Random(seed);
            var trainRows = new List<BinaryDataRow>();
            var testRows = new List<BinaryDataRow>();
            AddClassSplit(positives, trainRows, testRows, random,
                testFraction, minimumTrainPerClass, minimumTestPerClass);
            AddClassSplit(negatives, trainRows, testRows, random,
                testFraction, minimumTrainPerClass, minimumTestPerClass);
            StratifiedValidationFolds.ShuffleInPlace(trainRows, random);
            StratifiedValidationFolds.ShuffleInPlace(testRows, random);

            // keep the vector length and discard any weights from a previous fit
            if (data.Schema["Features"].Type is not VectorDataViewType { Size: > 0 } featureType)
                throw new ArgumentException("Features must be a vector with a known size.");

            var schema = BinaryDataRow.CreateSchema(featureType);

            return (
                ml.Data.LoadFromEnumerable(trainRows, schema),
                ml.Data.LoadFromEnumerable(testRows, schema));
        }

        /// <summary>
        /// rounds the test count while preserving the minimum number of rows in each subset
        /// </summary>
        private static void AddClassSplit(
            List<BinaryDataRow> rows,
            List<BinaryDataRow> train,
            List<BinaryDataRow> test,
            Random random,
            double fraction,
            int minTrain,
            int minTest)
        {
            StratifiedValidationFolds.ShuffleInPlace(rows, random);
            int requested = (int)Math.Round(rows.Count * fraction, MidpointRounding.AwayFromZero);
            int testCount = Math.Clamp(requested, minTest, rows.Count - minTrain);

            test.AddRange(rows.Take(testCount));
            train.AddRange(rows.Skip(testCount));
        }
    }

    /// <summary>
    /// stores the binary label and the feature vector for splitting, validation and feature importance
    /// </summary>
    public sealed class BinaryDataRow
    {
        public bool Label { get; set; }
        public float[] Features { get; set; } = [];

        /// <summary>
        /// preserve the input vector dimensions when rebuilding a data view from rows
        /// </summary>
        public static SchemaDefinition CreateSchema(VectorDataViewType featureType)
        {
            ArgumentNullException.ThrowIfNull(featureType);
            var schema = SchemaDefinition.Create(typeof(BinaryDataRow));
            schema[nameof(Features)].ColumnType = featureType;
            return schema;
        }
    }

    /// <summary>
    /// assigns half of the total training weight to each class
    /// </summary>
    public static class BinaryClassWeighting
    {
        /// <summary>
        /// calculates weights from the class counts in the current training set
        /// </summary>
        public static IEstimator<ITransformer> CreateWeightEstimator(MLContext ml, IDataView data)
        {
            var counts = ml.Data.CreateEnumerable<LabelRow>(data, reuseRowObject: false)
                .GroupBy(row => row.Label)
                .ToDictionary(group => group.Key, group => group.Count());

            int positiveCount = counts.GetValueOrDefault(true);
            int negativeCount = counts.GetValueOrDefault(false);
            float total = positiveCount + negativeCount;
            float positiveWeight = positiveCount > 0 ? total / (2 * positiveCount) : 1;
            float negativeWeight = negativeCount > 0 ? total / (2 * negativeCount) : 1;

            return ml.Transforms.CustomMapping<LabelRow, WeightRow>((input, output) =>
            {
                output.Weight = input.Label ? positiveWeight : negativeWeight;
            }, contractName: null);
        }

        private sealed class LabelRow
        {
            public bool Label { get; set; }
        }

        private sealed class WeightRow
        {
            public float Weight { get; set; }
        }
    }
}
