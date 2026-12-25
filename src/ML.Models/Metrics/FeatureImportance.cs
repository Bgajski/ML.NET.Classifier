using Microsoft.ML;
using Microsoft.ML.Data;
using ML.DataPreparation;

namespace ML.Models
{
    /// <summary>
    /// measures the drop in F1 for numeric inputs and the increase in log loss for text
    /// a positive change indicates worse predictions after shuffling
    /// </summary>
    public sealed record FeatureImportance(
        string Name, string Kind, double Baseline, double Shuffled, double Deviation, int Repeats)
    {
        public double Decrease => Baseline - Shuffled;

        // retain the direction of each repeat even when opposite changes cancel in the mean
        public int F1Drops { get; init; }
        public int F1Gains { get; init; }

        // fraction of training messages containing the pattern within each SMS class
        public (double Ham, double Spam)? SmsTrainingRates { get; init; }

        // measure changes in confidence even when the predicted classes stay the same
        public double? OriginalLogLoss { get; init; }
        public double? LogLossIncrease { get; init; }
        public double? ShuffledLogLoss => OriginalLogLoss + LogLossIncrease;
    }

    /// <summary>
    /// shuffles one test feature at a time while keeping the fitted model and threshold fixed
    /// </summary>
    public static class PermutationImportance
    {
        private const int Repeats = 5;

        public static IReadOnlyList<FeatureImportance> Binary(
            MLContext context, BinaryClassificationModel model, IDataView test,
            IReadOnlyList<string>? names, double baseline, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            var original = context.Data.CreateEnumerable<BinaryDataRow>(test, false).ToArray();
            var type = (VectorDataViewType)test.Schema["Features"].Type;
            var schema = BinaryDataRow.CreateSchema(type);
            var copy = original.Select(row => new BinaryDataRow
            {
                Features = (float[])row.Features.Clone(),
                Label = row.Label
            }).ToArray();
            var permuted = context.Data.LoadFromEnumerable(copy, schema);
            var results = new List<FeatureImportance>();

            for (int slot = 0; slot < type.Size; slot++)
            {
                token.ThrowIfCancellationRequested();
                string name = names?.Count == type.Size ? names[slot] : $"Feature {slot + 1}";
                var result = Measure(name, "Numeric feature", original.Length, baseline, order =>
                {
                    for (int i = 0; i < order.Length; i++)
                        copy[i].Features[slot] = original[order[i]].Features[slot];

                    var (scores, labels) = model.GetDecisionScores(permuted);
                    return SharedClassConfusionMatrix.AtThreshold(scores, labels, model.Threshold).F1;
                }, token);
                results.Add(result);

                // restore the original column including missing values before testing the next feature
                for (int i = 0; i < copy.Length; i++)
                    copy[i].Features[slot] = original[i].Features[slot];
            }

            return [.. results.OrderByDescending(row => row.Decrease)];
        }

        internal static FeatureImportance Measure(
            string name, string kind, int count, double baseline,
            Func<int[], double> score, CancellationToken token)
        {
            // use the same permutations for each feature
            var random = new Random(42);
            var order = Enumerable.Range(0, count).ToArray();
            var values = new double[Repeats];
            for (int i = 0; i < values.Length; i++)
            {
                token.ThrowIfCancellationRequested();
                random.Shuffle(order);
                values[i] = score(order);
            }

            double mean = values.Average();
            double spread = Math.Sqrt(values.Sum(value => Math.Pow(value - mean, 2)) / (Repeats - 1));
            return new FeatureImportance(name, kind, baseline, mean, spread, Repeats)
            {
                F1Drops = values.Count(value => value < baseline - 1e-12),
                F1Gains = values.Count(value => value > baseline + 1e-12)
            };
        }
    }
}
