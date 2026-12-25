using Microsoft.ML;
using ML.DataPreparation;
using ML.Models;

namespace ML.Evaluation
{
    /// <summary>
    /// calculates F1 for each fold and selects a threshold from the combined validation scores
    /// </summary>
    internal static class SharedClassCrossValidation
    {
        // target 99% spam precision on validation data only
        internal const double SpamPrecisionFloor = 0.99;

        /// <summary>
        /// scores each row with a model trained on the remaining folds
        /// uses the same reference threshold to compare F1 across folds
        /// </summary>
        internal static SharedClassValidationSummary? Evaluate(
            IEnumerable<StratifiedValidationFolds.Fold> folds,
            Func<StratifiedValidationFolds.Fold, (float[] Scores, bool[] Labels)> fitAndScore,
            bool probabilities,
            double? minimumPrecision,
            Action<string> stage,
            Func<IDataView, double?>? innerCutoff = null)
        {
            double reference = SharedClassThresholdOptimizer.ReferenceThreshold(probabilities);
            var foldF1 = new List<double>(StratifiedValidationFolds.Count);
            var foldCounts = new List<SharedClassConfusionMatrix>(StratifiedValidationFolds.Count);
            var pooledScores = new List<float>();
            var pooledLabels = new List<bool>();
            var tuned = new SharedClassConfusionMatrix();
            var baseline = new SharedClassConfusionMatrix();

            foreach (var fold in folds)
            {
                stage($"Validating fold {foldF1.Count + 1} of {StratifiedValidationFolds.Count}");
                var (scores, labels) = fitAndScore(fold);

                var atReference = SharedClassConfusionMatrix.AtThreshold(scores, labels, reference);
                foldF1.Add(atReference.F1);
                foldCounts.Add(atReference);
                baseline += atReference;
                if (innerCutoff != null)
                {
                    if (innerCutoff(fold.Training) is double cutoff)
                        tuned += SharedClassConfusionMatrix.AtThreshold(scores, labels, cutoff);
                    else
                        innerCutoff = null; // skip nested validation if a training fold is too small
                }

                pooledScores.AddRange(scores);
                pooledLabels.AddRange(labels);
            }

            if (foldF1.Count == 0)
                return null;

            stage("Optimizing decision threshold");
            var choice = SharedClassThresholdOptimizer.Select(
                pooledScores, pooledLabels, probabilities, minimumPrecision);

            var comparison = innerCutoff == null ? null : new BinaryThresholdComparison(baseline.F1, tuned.F1);
            double selected = comparison is { Improved: false } ? reference : choice.Threshold;
            var atSelected = selected == reference
                ? baseline
                : SharedClassConfusionMatrix.AtThreshold(pooledScores, pooledLabels, selected);
            return new SharedClassValidationSummary(
                foldF1.AsReadOnly(),
                selected,
                reference,
                minimumPrecision,
                choice.PrecisionTargetMet,
                pooledLabels.Count)
            {
                FoldCounts = foldCounts.AsReadOnly(),
                ReferenceCounts = baseline,
                SelectedCounts = atSelected,
                TunedCounts = comparison == null ? null : tuned,
                Comparison = comparison,
                Calibration = probabilities ? SharedClassCalibrationMetrics.Calculate(pooledScores, pooledLabels) : null
            };
        }
    }

    /// <summary>
    /// stores fold scores at the reference threshold and the threshold chosen for the final model
    /// </summary>
    public sealed record SharedClassValidationSummary(
        IReadOnlyList<double> FoldF1,
        double Threshold,
        double ReferenceThreshold,
        double? MinimumPrecision,
        bool PrecisionTargetMet,
        int Rows)
    {
        // these are validation counts, kept separate from the final test matrix
        public IReadOnlyList<SharedClassConfusionMatrix> FoldCounts { get; internal init; } = [];
        public SharedClassConfusionMatrix ReferenceCounts { get; internal init; }
        public SharedClassConfusionMatrix SelectedCounts { get; internal init; }
        public SharedClassConfusionMatrix? TunedCounts { get; internal init; }

        public BinaryThresholdComparison? Comparison { get; internal init; }

        public SharedClassCalibrationMetrics? Calibration { get; internal init; }

        public double Mean => FoldF1.Average();

        /// <summary>
        /// calculates the sample standard deviation of F1 before conversion to percentage points
        /// </summary>
        public double StandardDeviation
        {
            get
            {
                double mean = Mean;
                double squaredDifferences = FoldF1.Sum(f1 => (f1 - mean) * (f1 - mean));
                return Math.Sqrt(squaredDifferences / (FoldF1.Count - 1));
            }
        }
    }

    /// <summary>
    /// compares pooled F1 on the outer folds using the reference and inner-fold thresholds
    /// </summary>
    public sealed record BinaryThresholdComparison(double ReferenceF1, double TunedF1)
    {
        public bool Improved => TunedF1 > ReferenceF1;
    }
}
