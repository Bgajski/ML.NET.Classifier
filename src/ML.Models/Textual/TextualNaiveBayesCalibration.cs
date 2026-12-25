using Microsoft.ML;
using Microsoft.ML.Data;
using ML.DataPreparation;

namespace ML.Models
{
    /// <summary>
    /// calibrates Naive Bayes probabilities using only training data
    /// preserves the class ranking with a positive temperature
    /// </summary>
    internal static class TextualNaiveBayesCalibration
    {
        private const int FoldCount = 3;

        /// <summary>
        /// estimates the temperature from predictions on three validation folds
        /// learns the vocabulary and class balance separately for each fit
        /// </summary>
        public static double Fit(
            MLContext mlContext,
            IDataView train,
            Func<MLContext, IDataView, ITransformer> trainModel,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ArgumentNullException.ThrowIfNull(mlContext);
            ArgumentNullException.ThrowIfNull(train);
            ArgumentNullException.ThrowIfNull(trainModel);

            var rows = mlContext.Data.CreateEnumerable<TextualDataRow>(train, reuseRowObject: false);
            var folds = CreateFolds(rows, cancellationToken);
            if (folds.Length == 0)
                return 1.0;

            var predictions = new List<(float[] Scores, int Label)>();
            for (int fold = 0; fold < folds.Length; fold++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var context = new MLContext(seed: 42);
                var trainingRows = folds
                    .Where((_, index) => index != fold)
                    .SelectMany(group => group)
                    .ToArray();
                var fitting = context.Data.LoadFromEnumerable(trainingRows);
                var validation = context.Data.LoadFromEnumerable(folds[fold]);

                var model = trainModel(context, fitting);
                cancellationToken.ThrowIfCancellationRequested();

                // convert one-based ML.NET label keys to zero-based score indices
                var scored = model.Transform(validation);
                var scores = scored.GetColumn<float[]>("Score").ToArray();
                var labels = scored.GetColumn<uint>("Label").ToArray();
                for (int i = 0; i < scores.Length; i++)
                    predictions.Add((scores[i], (int)labels[i] - 1));
            }

            return SelectTemperature(predictions, cancellationToken);
        }

        /// <summary>
        /// keeps duplicate messages and variants of each SMS template in the same fold
        /// skips calibration if a class has fewer than three independent groups
        /// </summary>
        private static List<TextualDataRow>[] CreateFolds(IEnumerable<TextualDataRow> rows, CancellationToken token)
        {
            var groups = rows.GroupBy(row => row.Text, StringComparer.Ordinal).ToArray();
            if (groups.Any(group => group.Select(row => row.Label).Distinct().Count() != 1))
                throw new ArgumentException("The same training message has conflicting labels");

            var classes = groups
                .GroupBy(group => group.First().Label)
                .OrderBy(group => group.Key, StringComparer.Ordinal)
                .ToArray();

            if (classes.Length < 2)
                throw new ArgumentException("Training requires at least two classes");

            if (classes.Length == 2 && classes[0].Key == "ham" && classes[1].Key == "spam")
                return TextualSmsTemplateGroups.Folds(groups.SelectMany(group => group), FoldCount, token);

            if (classes.Any(group => group.Count() < FoldCount))
                return [];

            var folds = Enumerable.Range(0, FoldCount).Select(_ => new List<TextualDataRow>()).ToArray();
            var random = new Random(123);

            foreach (var label in classes)
            {
                // sort before shuffling to keep the folds independent of input order
                var items = label.OrderBy(group => group.Key, StringComparer.Ordinal).ToArray();
                for (int i = items.Length - 1; i > 0; i--)
                {
                    int j = random.Next(i + 1);
                    (items[i], items[j]) = (items[j], items[i]);
                }

                for (int i = 0; i < items.Length; i++)
                    folds[i % FoldCount].AddRange(items[i]);
            }

            return folds;
        }

        /// <summary>
        /// searches for the lowest validation log loss over temperatures from 1 to 100
        /// keeps the original probabilities if scaling does not improve the loss
        /// </summary>
        private static double SelectTemperature(
            List<(float[] Scores, int Label)> predictions,
            CancellationToken cancellationToken)
        {
            // compute log loss from log scores before rounding the probabilities
            double Loss(double logTemperature)
            {
                cancellationToken.ThrowIfCancellationRequested();
                double temperature = Math.Exp(logTemperature);
                double total = 0;
                foreach (var row in predictions)
                {
                    double maximum = row.Scores.Max();
                    double sum = row.Scores.Sum(score => Math.Exp((score - maximum) / temperature));
                    total += Math.Log(sum) + (maximum - row.Scores[row.Label]) / temperature;
                }

                return total / predictions.Count;
            }

            // reuse one loss evaluation at each step of the golden-section search
            double left = 0;
            double right = Math.Log(100);
            double ratio = (Math.Sqrt(5) - 1) / 2;
            double a = right - ratio * (right - left);
            double b = left + ratio * (right - left);
            double lossA = Loss(a);
            double lossB = Loss(b);

            for (int i = 0; i < 60; i++)
            {
                if (lossA < lossB)
                {
                    right = b;
                    b = a;
                    lossB = lossA;
                    a = right - ratio * (right - left);
                    lossA = Loss(a);
                }
                else
                {
                    left = a;
                    a = b;
                    lossA = lossB;
                    b = left + ratio * (right - left);
                    lossB = Loss(b);
                }
            }

            double best = (left + right) / 2;
            return Loss(best) < Loss(0) ? Math.Exp(best) : 1.0;
        }
    }
}
