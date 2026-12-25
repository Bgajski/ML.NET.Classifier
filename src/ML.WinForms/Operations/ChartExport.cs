using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms.DataVisualization.Charting;
using ML.Evaluation;
using ML.Models;
using ML.Visualization;
using ML.WinForms.Presentation;
using static ML.Visualization.EvaluationChartNames;

namespace ML.WinForms.Operations
{
    /// <summary>
    /// keeps the suggested filename and caption tied to the same chart selection
    /// </summary>
    internal sealed record ChartExport(string FileName, string Title, string Source, string Summary)
    {
        internal static ChartExport ForPreview(LoadedDataSet dataSet, string title)
        {
            // count preview rows after any edits or deletions
            var (rows, summary) = dataSet switch
            {
                { BinaryFeatures: { Count: > 0 } features } =>
                    (features[0].Groups.Sum(group => group.Count + group.Omitted),
                        features.Count == 1 ? "1 numeric feature" : $"{features.Count:N0} numeric features"),
                { TextualDistribution.Sms: { } sms } =>
                    (sms.Total, $"Ham {(double)sms.Ham.Count / sms.Total:P2}   |   " +
                        $"Spam {(double)sms.Spam.Count / sms.Total:P2}"),
                { TextualDistribution: { } text } => (text.Total, $"Labels {text.Categories.Count:N0}"),
                _ => throw new InvalidOperationException("Choose a dataset chart first.")
            };

            string count = rows == 1 ? "1 preview row" : $"{rows:N0} preview rows";
            string file = Path.GetFileName(dataSet.FilePath);
            string source = dataSet.PreviewEdited ? $"Edited preview   |   {file}" : file;
            return new(ChartFile.ForPreview(dataSet.FilePath, title), title, source, $"{count}   |   {summary}");
        }

        internal static ChartExport ForTest(string file, string model, string title, ModelTrainingResult result)
        {
            var ranking = result.PrecisionRecall
                ?? throw new InvalidOperationException("The selected model has no two-class test results.");

            string summary = (title, result) switch
            {
                (ClassMetrics, ModelTrainingResult.Binary binary) =>
                    $"Accuracy {binary.Model.Accuracy:P2}   |   F1 {binary.F1:P2}",
                (RocCurve, ModelTrainingResult.Binary binary) =>
                    $"ROC AUC {SharedClassRocChart.FormatAuc(binary.Roc.Auc)}",
                (RocCurve, ModelTrainingResult.Textual { Roc: { } roc }) =>
                    $"ROC AUC {SharedClassRocChart.FormatAuc(roc.Auc)}",
                (PrecisionRecallCurve, _) => $"AP {ranking.AveragePrecision:P2}   |   Baseline {ranking.Baseline:P2}",
                (ConfusionMatrix, _) => MatrixSummary(result.TestCounts),
                (CumulativeGains, ModelTrainingResult.Textual { SmsGains: { } gains }) => TextualSmsGainsSummary(gains),
                _ => throw new InvalidOperationException("Choose an evaluation chart first.")
            };

            string source = $"{model}   |   {Path.GetFileName(file)}";
            if (result is ModelTrainingResult.Textual && title is (PrecisionRecallCurve or RocCurve))
                source += $"   |   Target {result.Target}";

            return new(ChartFile.ForTest(model, title), title, source, $"{ranking.Total:N0} test rows   |   {summary}");
        }

        private static string MatrixSummary(SharedClassConfusionMatrix counts)
        {
            return $"{counts.Correct:N0} correct   |   {counts.Incorrect:N0} incorrect";
        }

        private static string TextualSmsGainsSummary(TextualSmsGainsData gains)
        {
            var point = gains.SpamReview();
            return $"{point.Population:P2} inspected   |   {point.Gain:P2} of spam captured   |   " +
                $"{point.Found:N0} / {point.ClassSize:N0} spam found   |   Lift {point.Lift:F2}×";
        }

        /// <summary>
        /// render the caption and plot on the UI thread before copying or saving the PNG
        /// </summary>
        internal byte[] CapturePng(Chart chart, ChartFonts fonts)
        {
            using var input = new MemoryStream();
            chart.SaveImage(input, ChartImageFormat.Png);
            input.Position = 0;
            using var plot = new Bitmap(input);
            using var probe = new Bitmap(1, 1);
            probe.SetResolution(plot.HorizontalResolution, plot.VerticalResolution);
            using var measure = Graphics.FromImage(probe);
            measure.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            using var format = new StringFormat { Trimming = StringTrimming.None };

            int pad = (int)Math.Ceiling(fonts.Label.GetHeight(measure) / 2);
            int width = plot.Width - 4 * pad;
            int Height(string text, Font font) =>
                (int)Math.Ceiling(measure.MeasureString(text, font, width, format).Height) + 1;

            int title = Height(Title, fonts.ExportTitle);
            int source = Height(Source, fonts.Label);
            int summary = Height(Summary, fonts.Heading);
            int stripTop = pad * 2 + title + source;
            int plotTop = stripTop + summary + 2 * pad;

            using var image = new Bitmap(plot.Width, plot.Height + plotTop);
            image.SetResolution(plot.HorizontalResolution, plot.VerticalResolution);
            using (var graphics = Graphics.FromImage(image))
            {
                graphics.Clear(InterfaceTheme.Paper);
                graphics.TextRenderingHint = measure.TextRenderingHint;
                using var heading = new SolidBrush(InterfaceTheme.Heading);
                using var accent = new SolidBrush(InterfaceTheme.Accent);
                using var background = new SolidBrush(InterfaceTheme.Selected);

                graphics.FillRectangle(background, 0, stripTop, image.Width, plotTop - stripTop);
                graphics.DrawString(Title, fonts.ExportTitle, heading,
                    new RectangleF(2 * pad, pad, width, title), format);
                graphics.DrawString(Source, fonts.Label, accent,
                    new RectangleF(2 * pad, pad + title, width, source), format);
                graphics.DrawString(Summary, fonts.Heading, heading,
                    new RectangleF(2 * pad, stripTop + pad, width, summary), format);
                graphics.DrawImageUnscaled(plot, 0, plotTop);
            }

            using var output = new MemoryStream();
            image.Save(output, ImageFormat.Png);
            return output.ToArray();
        }
    }

    /// <summary>
    /// names exported chart files and saves each PNG in a single replacement
    /// </summary>
    internal static class ChartFile
    {
        internal static string ForPreview(string dataSet, string chart)
        {
            string name = Path.GetFileNameWithoutExtension(dataSet);
            if (name.EndsWith("_bin", StringComparison.OrdinalIgnoreCase) ||
                name.EndsWith("_txt", StringComparison.OrdinalIgnoreCase))
                name = name[..^4];

            // keep the saved filenames independent of the dropdown labels
            string measure = chart switch
            {
                DataSetChartTypeProvider.ScaledMean => "scaled_means",
                DataSetChartTypeProvider.FeatureTotal => "feature_totals",
                _ => FilePart(chart, "chart")
            };

            return $"{FilePart(name, "dataset")}_{measure}.png";
        }

        internal static string ForTest(string model, string chart)
        {
            string algorithm = model switch
            {
                ClassifierNames.LogisticRegression => "logistic_regression",
                ClassifierNames.AveragedPerceptron => "averaged_perceptron",
                ClassifierNames.FastForest => "fast_forest",
                ClassifierNames.NaiveBayes => "naive_bayes",
                _ => FilePart(model, "model")
            };

            string measure = chart switch
            {
                ClassMetrics => "precision_and_recall",
                RocCurve => "roc_curve",
                PrecisionRecallCurve => "precision_recall_curve",
                ConfusionMatrix => "confusion_matrix",
                CumulativeGains => "cumulative_gains",
                _ => FilePart(chart, "chart")
            };

            return $"{algorithm}_{measure}.png";
        }

        private static string FilePart(string value, string fallback)
        {
            string part = Regex.Replace(value.ToLowerInvariant(), @"[^\p{L}\p{Nd}]+", "_").Trim('_');
            if (part.Length > 70)
                part = part[..70].TrimEnd('_');

            return part.Length > 0 ? part : fallback;
        }

        /// <summary>
        /// replaces the destination only after the temporary file has been written
        /// </summary>
        internal static void Save(string destination, string inputPath, Action<Stream> write)
        {
            string path = Path.GetFullPath(destination);
            if (string.Equals(path, Path.GetFullPath(inputPath), StringComparison.OrdinalIgnoreCase))
                throw new IOException("Choose a different file name to keep the original dataset.");

            string temporary = Path.Combine(Path.GetDirectoryName(path)!, $".{Guid.NewGuid():N}.tmp");
            var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None);
            try
            {
                using (file)
                {
                    write(file);
                }

                // close the file before renaming it on Windows
                File.Move(temporary, path, overwrite: true);
            }
            catch
            {
                File.Delete(temporary);
                throw;
            }
        }
    }
}
