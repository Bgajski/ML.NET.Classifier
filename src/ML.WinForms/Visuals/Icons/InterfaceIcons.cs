using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using ML.Models;
using ML.Visualization;

namespace ML.WinForms.Presentation
{
    internal sealed class InterfaceIcons : IDisposable
    {
        private const int Tile = 96;
        private const int Columns = 10;
        private const int Rows = 7;
        private readonly Bitmap _atlas;
        private readonly Dictionary<(IconId Id, int Pixels, bool OnBlue, int Color, int TrailingSpace), Bitmap> _images = new();

        public InterfaceIcons()
        {
            using var source = new Bitmap(typeof(InterfaceIcons).Assembly
                .GetManifestResourceStream("ML.WinForms.Icons.png")
                ?? throw new InvalidOperationException("The interface icon resource is missing."));
            if (source.Width != Columns * Tile || source.Height != 2 * Rows * Tile)
                throw new InvalidOperationException("Unexpected interface icon dimensions.");

            _atlas = new Bitmap(source);
        }

        public Bitmap Get(IconId id, int pixels, bool onBlue = false, Color? tint = null, int trailingSpace = 0)
        {
            var key = (id, pixels, onBlue, tint?.ToArgb() ?? 0, trailingSpace);
            if (_images.TryGetValue(key, out var cached))
                return cached;

            // isolate the source tile
            int column = (int)id % Columns;
            int row = (int)id / Columns + (onBlue ? Rows : 0);
            using var tile = _atlas.Clone(new Rectangle(column * Tile, row * Tile, Tile, Tile), PixelFormat.Format32bppArgb);
            using var attributes = new ImageAttributes();
            if (tint is Color color)
            {
                attributes.SetColorMatrix(new ColorMatrix
                {
                    Matrix00 = 0, Matrix11 = 0, Matrix22 = 0,
                    Matrix40 = color.R / 255f, Matrix41 = color.G / 255f, Matrix42 = color.B / 255f
                });
            }

            var image = new Bitmap(pixels + trailingSpace, pixels, PixelFormat.Format32bppPArgb);
            using var graphics = Graphics.FromImage(image);
            graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            graphics.PixelOffsetMode = PixelOffsetMode.Half;
            graphics.DrawImage(tile, new Rectangle(0, 0, pixels, pixels), 0, 0, Tile, Tile, GraphicsUnit.Pixel, attributes);
            _images.Add(key, image);
            return image;
        }

        public void Dispose()
        {
            foreach (var image in _images.Values)
                image.Dispose();
            _images.Clear();
            _atlas.Dispose();
        }

        internal static IconId ForMenu(string text) => text switch
        {
            ClassifierNames.LogisticRegression => IconId.Logistic,
            ClassifierNames.AveragedPerceptron => IconId.Perceptron,
            ClassifierNames.FastForest => IconId.Forest,
            ClassifierNames.NaiveBayes => IconId.Bayes,
            DataSetChartTypeProvider.ScaledMean => IconId.ScaledMean,
            DataSetChartTypeProvider.FeatureTotal => IconId.FeatureTotal,
            DataSetChartTypeProvider.Pie => IconId.Pie,
            EvaluationChartNames.ClassMetrics => IconId.ClassMetrics,
            EvaluationChartNames.RocCurve => IconId.RocCurve,
            EvaluationChartNames.PrecisionRecallCurve => IconId.PrecisionRecallCurve,
            EvaluationChartNames.ConfusionMatrix => IconId.ConfusionMatrix,
            EvaluationChartNames.CumulativeGains => IconId.CumulativeGains,
            _ => IconId.Models
        };

        internal static IconId ForMetric(MetricId id) => id switch
        {
            MetricId.Metrics => IconId.Metrics,
            MetricId.Accuracy => IconId.Accuracy,
            MetricId.Precision => IconId.Precision,
            MetricId.Recall => IconId.Recall,
            MetricId.F1 => IconId.F1,
            MetricId.MacroAccuracy => IconId.MacroAccuracy,
            MetricId.MicroAccuracy => IconId.MicroAccuracy,
            MetricId.LogLoss => IconId.LogLoss,
            MetricId.MacroF1 => IconId.MacroF1,
            MetricId.Validation => IconId.Validation,
            MetricId.Fold => IconId.Fold,
            MetricId.MeanF1 => IconId.MeanF1,
            MetricId.F1Deviation => IconId.FoldF1Deviation,
            MetricId.ShuffleDeviation => IconId.ShuffleDeviation,
            MetricId.ReferenceThreshold => IconId.ReferenceThreshold,
            MetricId.SelectedThreshold => IconId.SelectedThreshold,
            MetricId.Importance => IconId.Importance,
            MetricId.F1Decrease or MetricId.NegativeDecrease => IconId.F1Decrease,
            MetricId.LogLossIncrease => IconId.LogLossIncrease,
            MetricId.Calibration => IconId.Calibration,
            MetricId.Brier => IconId.Brier,
            MetricId.Ece => IconId.Ece,
            MetricId.Band => IconId.Band,
            MetricId.Ppv => IconId.Ppv,
            MetricId.Npv => IconId.Npv,
            MetricId.Tpr => IconId.Tpr,
            MetricId.Tnr => IconId.Tnr,
            MetricId.RocAuc => IconId.Auc,
            MetricId.AveragePrecision => IconId.Ap,
            MetricId.BaselinePrecision => IconId.Baseline,
            MetricId.RocCurve => IconId.RocCurve,
            MetricId.Inspected => IconId.Scores,
            MetricId.SpamCaptured => IconId.Recall,
            MetricId.SpamFound => IconId.SpamTpr,
            MetricId.Lift or MetricId.Gains => IconId.CumulativeGains,
            MetricId.PrecisionRecall => IconId.PrecisionRecallCurve,
            MetricId.ModelResult => IconId.Performance,
            MetricId.Information or MetricId.ConfidenceInterval => IconId.Scores,
            MetricId.Matrix => IconId.ConfusionMatrix,
            MetricId.TrueNegative => IconId.Tn,
            MetricId.FalsePositive => IconId.Fp,
            MetricId.FalseNegative => IconId.Fn,
            MetricId.TruePositive => IconId.Tp,
            _ => throw new ArgumentOutOfRangeException(nameof(id))
        };

        // keep the icons in the same order as the guide paragraphs
        internal static readonly IconId[] ModelSteps = [IconId.Training, IconId.Prediction];

        private static readonly IconId[] ClassMetricIcons = [IconId.ClassMetrics, IconId.Ppv, IconId.Tpr, IconId.Npv, IconId.Tnr];

        private static readonly IconId[] SmsMatrixIcons = [IconId.ClassMetrics, IconId.Npv, IconId.Tnr, IconId.Ppv, IconId.Tpr];

        internal static IconId[] ForChart(IconId chart, bool isSms = false) => chart switch
        {
            IconId.ClassMetrics => [.. ClassMetricIcons, IconId.Fp, IconId.Fn],
            IconId.RocCurve => [IconId.Auc, IconId.Tpr, IconId.Fp, IconId.Baseline],
            IconId.PrecisionRecallCurve => [IconId.Ap, IconId.Baseline, IconId.Precision, IconId.Recall, IconId.PrecisionRecallCurve],
            IconId.CumulativeGains => [IconId.CumulativeGains, IconId.Performance, IconId.Scores, IconId.Recall,
                IconId.SpamTpr, IconId.Baseline, IconId.CumulativeGains],
            IconId.ConfusionMatrix => [IconId.MatrixRows, IconId.MatrixColumns, IconId.MatrixDiagonal,
                IconId.Tn, IconId.Fp, IconId.Fn, IconId.Tp, .. (isSms ? SmsMatrixIcons : [])],
            _ => throw new ArgumentOutOfRangeException(nameof(chart))
        };
    }

    // the sequence matches Icons/Source/tiles.json
    internal enum IconId
    {
        OpenCsv, TrainModel, Models, Metrics, Performance, Scores,
        CancelTraining, Reset, Exit, SaveChart, Logistic, Perceptron,
        Forest, Bayes, ScaledMean, FeatureTotal, Pie, ClassMetrics,
        RocCurve, PrecisionRecallCurve, ConfusionMatrix, CumulativeGains, Accuracy, Precision,
        Recall, F1, MacroAccuracy, MicroAccuracy, LogLoss, MacroF1,
        Validation, Fold, MeanF1, FoldF1Deviation, ReferenceThreshold, SelectedThreshold,
        Importance, F1Decrease, LogLossIncrease, ShuffleDeviation, Calibration, Brier,
        Ece, Band, Ppv, Npv, Tpr, Tnr,
        Auc, Ap, Baseline, ConfidenceInterval, Tp, Tn,
        Fp, Fn, HamTpr, HamFpr, SpamTpr, SpamFpr,
        Training, Prediction, MatrixRows, MatrixColumns, MatrixDiagonal
    }
}
