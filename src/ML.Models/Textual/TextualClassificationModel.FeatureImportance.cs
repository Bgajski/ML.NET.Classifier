using Microsoft.ML;
using Microsoft.ML.Data;

namespace ML.Models
{
    public partial class TextualClassificationModel
    {
        private sealed class VectorRow
        {
            public VBuffer<float> Features { get; set; }
        }

        // select candidates by class frequency differences in training messages only
        private IEnumerable<(int Index, string Name, string Kind, double[] Rates)> Candidates(
            IDataView training, CancellationToken token)
        {
            var data = Transform(training);
            var column = data.Schema["Features"];
            VBuffer<ReadOnlyMemory<char>> slots = default;
            column.GetSlotNames(ref slots);
            if (slots.Length == 0)
                yield break;

            var labels = training.GetColumn<string>("Label").Select(s => Array.IndexOf(_classNames, s)).ToArray();
            var totals = new int[_classNames.Length];
            var counts = new Dictionary<int, int[]>();
            int index = 0;
            foreach (var row in _ml.Data.CreateEnumerable<VectorRow>(data, reuseRowObject: true))
            {
                token.ThrowIfCancellationRequested();
                int c = labels[index++];
                totals[c]++;
                foreach (var (slot, value) in row.Features.Items())
                {
                    if (value == 0)
                        continue;
                    if (!counts.TryGetValue(slot, out var presence))
                        counts[slot] = presence = new int[totals.Length];
                    presence[c]++;
                }
            }

            var candidates = new List<(int Index, string Name, string Kind, double Contrast, double[] Rates)>();
            foreach (var (slot, frequency) in counts)
            {
                token.ThrowIfCancellationRequested();
                int support = frequency.Sum();
                if (support < Math.Max(1, labels.Length / 500) || support == labels.Length)
                    continue;

                var rates = frequency.Select((n, c) => (double)n / totals[c]).ToArray();
                string raw = slots.GetItemOrDefault(slot).ToString();
                bool chars = raw.StartsWith("Char", StringComparison.OrdinalIgnoreCase);
                string name = System.Text.RegularExpressions.Regex.Replace(raw, @"^(Char|Word)[.:_]\s*", "",
                    System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                if (chars)
                {
                    name = name.Replace("|", "").Replace("␂", "‹").Replace("␃", "›")
                        .Replace("< >", "·").Replace("<STX>", "‹").Replace("<ETX>", "›")
                        .Replace("␠", "·").Replace(' ', '·').Replace("<·>", "·");
                }
                else
                    name = name.Replace("|", " ");

                if (string.IsNullOrWhiteSpace(name) || name.Any(char.IsControl))
                    continue;

                candidates.Add((slot, name, chars ? "Character pattern" : "Word or phrase",
                    rates.Max() - rates.Min(), rates));
            }

            foreach (var family in candidates.GroupBy(item => item.Kind))
                foreach (var feature in family.OrderByDescending(c => c.Contrast).ThenBy(c => c.Index).Take(8))
                    yield return (feature.Index, feature.Name, feature.Kind, feature.Rates);
        }

        /// <summary>
        /// shuffles one fitted text feature at a time and ranks features by the increase in log loss
        /// uses the drop in F1 to break ties
        /// </summary>
        public IReadOnlyList<FeatureImportance> MeasureImportance(
            IDataView training, IDataView test, TextualModelEvaluation evaluation, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            if (_featurePredictor == null)
                throw new InvalidOperationException("Train the text classifier first.");

            var testFeatures = Transform(test);
            var schema = SchemaDefinition.Create(typeof(VectorRow));
            schema[nameof(VectorRow.Features)].ColumnType = testFeatures.Schema["Features"].Type;
            var original = _ml.Data.CreateEnumerable<VectorRow>(testFeatures, false).ToArray();
            var rows = evaluation.Observations;
            if (original.Length != rows.Count)
                throw new ArgumentException("The scored messages and the feature vectors must match.");

            double originalLoss = rows.Average(row => row.Loss);
            int[] predicted = rows.Select(r => r.Predicted).ToArray();
            int[] actual = new int[_classNames.Length];
            foreach (var row in rows)
                actual[row.Actual]++;

            double Score(int[] decisions)
            {
                var hits = new int[actual.Length];
                var totals = new int[actual.Length];
                for (int i = 0; i < decisions.Length; i++)
                {
                    int c = decisions[i];
                    totals[c]++;
                    if (c == rows[i].Actual)
                        hits[c]++;
                }
                double F1(int c) => F1ScoreCalculator.FromCounts(hits[c], totals[c], actual[c]);
                return hits.Length == 2 ? F1(1) : Enumerable.Range(0, hits.Length).Average(F1);
            }

            var results = new List<FeatureImportance>();
            foreach (var (slot, name, kind, rates) in Candidates(training, token))
            {
                token.ThrowIfCancellationRequested();
                var values = original.Select(row => row.Features.GetItemOrDefault(slot)).ToArray();
                if (values.All(value => value == values[0]))
                    continue;

                double lossChange = 0;
                double Rescore(int[] order)
                {
                    // score only messages whose feature value changed
                    var changed = Enumerable.Range(0, order.Length)
                        .Where(i => values[i] != values[order[i]]).ToArray();
                    if (changed.Length == 0)
                        return evaluation.F1Score;

                    var replacement = changed.Select(i => new VectorRow
                    {
                        Features = ReplaceSlot(original[i].Features, slot, values[order[i]])
                    });
                    var view = _ml.Data.LoadFromEnumerable(replacement, schema);
                    var decisions = (int[])predicted.Clone();
                    int k = 0;
                    foreach (var scores in _featurePredictor.Transform(view).GetColumn<float[]>("Score"))
                    {
                        token.ThrowIfCancellationRequested();
                        var p = Probabilities(scores);
                        int index = changed[k++];
                        var observation = rows[index];
                        lossChange += observation.LogLossChange(p[observation.Actual]);
                        decisions[index] = evaluation.Threshold is double cutoff
                            ? (p[1] >= cutoff ? 1 : 0)
                            : Array.IndexOf(p, p.Max());
                    }
                    return Score(decisions);
                }

                var item = PermutationImportance.Measure(name, kind, rows.Count, evaluation.F1Score, Rescore, token);

                // include unchanged messages in the mean with a loss change of zero
                results.Add(item with
                {
                    SmsTrainingRates = IsSms ? (rates[0], rates[1]) : null,
                    OriginalLogLoss = originalLoss,
                    LogLossIncrease = lossChange / rows.Count / item.Repeats
                });
            }

            var ranked = results.OrderByDescending(row => row.LogLossIncrease)
                .ThenByDescending(row => row.Decrease);
            return [.. ranked];
        }

        // preserve the sorted indices without expanding a sparse vector
        private static VBuffer<float> ReplaceSlot(VBuffer<float> source, int slot, float value)
        {
            var values = source.GetValues();
            if (source.IsDense)
            {
                var copy = values.ToArray();
                copy[slot] = value;
                return new VBuffer<float>(source.Length, copy);
            }

            var indices = source.GetIndices();
            int position = indices.BinarySearch(slot);
            int start = position < 0 ? ~position : position;
            int end = position < 0 ? start : start + 1;
            int next = value == 0 ? start : start + 1;
            int size = values.Length - end + next;
            var updated = new float[size];
            var slots = new int[size];
            indices[..start].CopyTo(slots);
            values[..start].CopyTo(updated);
            if (value != 0)
            {
                slots[start] = slot;
                updated[start] = value;
            }
            indices[end..].CopyTo(slots.AsSpan(next));
            values[end..].CopyTo(updated.AsSpan(next));
            return new VBuffer<float>(source.Length, size, updated, slots);
        }
    }
}
