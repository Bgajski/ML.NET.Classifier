using System.Text.RegularExpressions;

namespace ML.DataPreparation
{
    /// <summary>
    /// groups SMS variants for splitting without changing the text used for training
    /// </summary>
    public static class TextualSmsTemplateGroups
    {
        /// <summary>
        /// normalizes case, whitespace and numbers to match variations of the same message
        /// </summary>
        public static string TemplateKey(string message)
        {
            string text = Regex.Replace(message.Trim().ToLowerInvariant(), @"\s+", " ");
            return Regex.Replace(text, @"\d+", "0");
        }

        /// <summary>
        /// returns no folds when a class has too few distinct templates
        /// </summary>
        public static List<TextualDataRow>[] Folds(IEnumerable<TextualDataRow> rows, int count, CancellationToken token)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(count, 2);
            return Partition(rows, Enumerable.Repeat(1, count).ToArray(), token);
        }

        internal static (List<TextualDataRow> Training, List<TextualDataRow> Test) Holdout(
            IEnumerable<TextualDataRow> rows, CancellationToken token)
        {
            var parts = Partition(rows, [4, 1], token);
            if (parts.Length == 0)
                throw new ArgumentException(
                    "Ham and spam each need at least two distinct message templates. " +
                    "Changes in case, whitespace or numbers alone count as one template.");

            return (parts[0], parts[1]);
        }

        private sealed record Template(TextualDataRow[] Rows, int Ham, int Spam);

        /// <summary>
        /// assigns whole templates while balancing the number of messages per class
        /// places templates containing both labels first
        /// </summary>
        private static List<TextualDataRow>[] Partition(IEnumerable<TextualDataRow> rows, int[] shares, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            var groups = rows.GroupBy(row =>
            {
                token.ThrowIfCancellationRequested();
                return TemplateKey(row.Text);
            }, StringComparer.Ordinal).OrderBy(group => group.Key, StringComparer.Ordinal)
                .Select(group => new Template(
                    [.. group.OrderBy(row => row.Text, StringComparer.Ordinal)],
                    group.Count(row => row.Label == "ham"),
                    group.Count(row => row.Label == "spam")))
                .ToArray();

            int hamLeft = groups.Count(group => group.Ham > 0);
            int spamLeft = groups.Count(group => group.Spam > 0);
            if (hamLeft < shares.Length || spamLeft < shares.Length)
                return [];

            // shuffle groups of equal priority using a fixed seed
            new Random(42).Shuffle(groups);
            var parts = shares.Select(_ => new List<TextualDataRow>()).ToArray();
            int[] ham = new int[shares.Length];
            int[] spam = new int[shares.Length];
            foreach (var group in groups.OrderByDescending(g => g.Ham > 0 && g.Spam > 0)
                .ThenByDescending(g => g.Rows.Length))
            {
                token.ThrowIfCancellationRequested();
                // reserve the remaining templates for subsets missing a class
                bool needHam = group.Ham > 0 && hamLeft == ham.Count(n => n == 0);
                bool needSpam = group.Spam > 0 && spamLeft == spam.Count(n => n == 0);
                int selected = -1;
                double best = double.PositiveInfinity;
                for (int i = 0; i < parts.Length; i++)
                {
                    if ((needHam && ham[i] > 0) || (needSpam && spam[i] > 0))
                        continue;

                    // compare the increase in squared class counts relative to each target size
                    double cost = (group.Ham * (2d * ham[i] + group.Ham) +
                        group.Spam * (2d * spam[i] + group.Spam)) / shares[i];
                    if (cost < best)
                    {
                        best = cost;
                        selected = i;
                    }
                }

                parts[selected].AddRange(group.Rows);
                ham[selected] += group.Ham;
                spam[selected] += group.Spam;
                if (group.Ham > 0)
                    hamLeft--;
                if (group.Spam > 0)
                    spamLeft--;
            }

            return parts;
        }
    }
}
