using Microsoft.ML.Data;

namespace ML.Models
{
    /// <summary>
    /// stores a prediction, its loss and the sampling unit for the confidence interval
    /// groups SMS variants by template and treats other messages individually
    /// </summary>
    public readonly record struct TextualObservation(int Actual, int Predicted, double Loss, int SamplingUnit)
    {
        /// <summary>
        /// calculates the change in loss as ln(original probability / shuffled probability)
        /// uses the probability of the actual class in both terms
        /// </summary>
        public double LogLossChange(float shuffledProbability) => ProbabilityLoss(shuffledProbability) - Loss;

        // apply the same lower bound to both probabilities to avoid taking the logarithm of zero
        internal static double ProbabilityLoss(float probability) =>
            -Math.Log(Math.Clamp(probability, 1e-15f, 1f));
    }

    /// <summary>
    /// separates threshold-based decisions from probability estimates and ranking scores
    /// </summary>
    public sealed class TextualModelEvaluation
    {
        public double? Threshold { get; }
        public IReadOnlyList<TextualObservation> Observations { get; }

        /// <summary>
        /// stores ML.NET metrics for the original probabilities and highest-scoring class
        /// </summary>
        public MulticlassClassificationMetrics NativeMetrics { get; }

        /// <summary>
        /// stores the confusion matrix and accuracy for the selected decision rule
        /// </summary>
        public MulticlassClassificationMetrics DecisionMetrics { get; }

        public double LogLoss => NativeMetrics.LogLoss;
        public double F1Score => F1ScoreCalculator.FromTextualMetrics(DecisionMetrics);

        // rank predictions only when the model has two classes
        public (IReadOnlyList<float> Scores, IReadOnlyList<bool> Labels)? Ranking { get; }

        internal TextualModelEvaluation(
            MulticlassClassificationMetrics nativeMetrics,
            MulticlassClassificationMetrics decisionMetrics,
            double? threshold,
            (float[] Scores, bool[] Labels)? ranking,
            TextualObservation[] observations)
        {
            Observations = Array.AsReadOnly(observations);
            NativeMetrics = nativeMetrics;
            DecisionMetrics = decisionMetrics;
            Threshold = threshold;
            if (ranking is { } rows)
                Ranking = (Array.AsReadOnly(rows.Scores), Array.AsReadOnly(rows.Labels));
        }
    }
}
