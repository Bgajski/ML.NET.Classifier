namespace ML.Evaluation
{
    /// <summary>
    /// compares predicted probabilities with the observed frequency of the target class
    /// weights each probability band by its number of observations
    /// </summary>
    public sealed class SharedClassCalibrationMetrics
    {
        public const int BandCount = 5;

        public int Count { get; }
        public double MeanProbability { get; }
        public double ObservedRate { get; }
        public double BrierScore { get; }
        public double ExpectedCalibrationError { get; }
        public IReadOnlyList<Band> Bands { get; }

        /// <summary>
        /// calculates the gap between mean probability and observed frequency in a nonempty band
        /// </summary>
        public sealed record Band(int Index, int Count, int Positives, double MeanProbability)
        {
            public double ObservedRate => (double)Positives / Count;
            public double Gap => MeanProbability - ObservedRate;
        }

        private SharedClassCalibrationMetrics(List<Band> bands, double squaredError)
        {
            Bands = bands.AsReadOnly();
            Count = bands.Sum(band => band.Count);
            MeanProbability = bands.Sum(band => band.Count * band.MeanProbability) / Count;
            ObservedRate = (double)bands.Sum(band => band.Positives) / Count;
            BrierScore = squaredError / Count;
            ExpectedCalibrationError = bands.Sum(band => band.Count * Math.Abs(band.Gap)) / Count;
        }

        public static SharedClassCalibrationMetrics Calculate(
            IReadOnlyList<float> probabilities, IReadOnlyList<bool> labels)
        {
            ArgumentNullException.ThrowIfNull(probabilities);
            ArgumentNullException.ThrowIfNull(labels);
            if (probabilities.Count == 0 || probabilities.Count != labels.Count)
                throw new ArgumentException("Supply one probability and one label for each validation row.");

            int[] counts = new int[BandCount];
            int[] positives = new int[BandCount];
            double[] sums = new double[BandCount];
            double squaredError = 0;
            for (int i = 0; i < probabilities.Count; i++)
            {
                double probability = probabilities[i];
                if (!double.IsFinite(probability) || probability < 0 || probability > 1)
                    throw new ArgumentOutOfRangeException(nameof(probabilities), "Probabilities must be between 0 and 1.");

                // include the lower limit of each band and assign 1 to the last band
                int index = Math.Min((int)(probability * BandCount), BandCount - 1);
                int outcome = labels[i] ? 1 : 0;
                counts[index]++;
                positives[index] += outcome;
                sums[index] += probability;
                double error = probability - outcome;
                squaredError += error * error;
            }

            var bands = new List<Band>(BandCount);
            for (int i = 0; i < BandCount; i++)
            {
                if (counts[i] > 0)
                    bands.Add(new Band(i, counts[i], positives[i], sums[i] / counts[i]));
            }

            return new SharedClassCalibrationMetrics(bands, squaredError);
        }
    }
}
