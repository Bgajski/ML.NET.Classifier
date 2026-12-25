using System.Windows.Forms.DataVisualization.Charting;
using ML.Data;

namespace ML.Visualization
{
    /// <summary>
    /// compares scaled means or feature totals for both outcomes
    /// </summary>
    public class BinaryDataSetChart
    {
        /// <summary>
        /// identifies the outcome by its label regardless of the CSV row order
        /// </summary>
        public static string OutcomeName(string outcome) => outcome switch
        {
            "1" => "Positive",
            "0" => "Negative",
            _ => outcome
        };

        // assign light and dark shades in feature order
        private static readonly (Color Light, Color Dark)[] FeatureColors =
        [
            (Color.FromArgb(237, 178, 67), Color.FromArgb(121, 60, 0)),
            (Color.FromArgb(112, 186, 238), Color.FromArgb(3, 67, 120)),
            (Color.FromArgb(128, 204, 179), Color.FromArgb(0, 85, 65)),
            (Color.FromArgb(221, 147, 188), Color.FromArgb(119, 23, 79)),
            (Color.FromArgb(155, 167, 230), Color.FromArgb(52, 53, 117)),
            (Color.FromArgb(241, 158, 134), Color.FromArgb(134, 40, 29)),
            (Color.FromArgb(138, 198, 206), Color.FromArgb(0, 79, 91)),
            (Color.FromArgb(191, 210, 117), Color.FromArgb(61, 82, 11))
        ];

        /// <summary>
        /// returns the color pair for a plotted feature
        /// </summary>
        public static (Color Light, Color Dark) FeaturePair(int index) =>
            FeatureColors[index % FeatureColors.Length];

        /// <summary>
        /// selects raw totals instead of scaled means
        /// </summary>
        public bool ShowTotals { get; set; }

        /// <summary>
        /// reuses the preview statistics when switching between scaled means and totals
        /// </summary>
        public void DisplayDataOnChart(
            Chart chart,
            IReadOnlyList<BinaryFeatureStatistics> features,
            SeriesChartType chartType,
            string outcomeColumn)
        {
            ArgumentNullException.ThrowIfNull(chart);
            if (chartType != SeriesChartType.Column)
                throw new ArgumentOutOfRangeException(nameof(chartType));

            bool hasNegativeValues = features.Any(feature => feature.HasNegativeValues);
            string measure = ShowTotals ? DataSetChartTypeProvider.FeatureTotal : DataSetChartTypeProvider.ScaledMean;
            var area = ChartStyle.Prepare(chart, "Feature", measure);
            ConfigureAxes(area, hasNegativeValues);
            ReserveAxisSpace(chart, area.AxisY, features, hasNegativeValues);
            DataSetChartLayout.Attach(chart, area);

            var targets = AddFeatureLabels(area, features);
            for (int classIndex = 0; classIndex < features[0].Groups.Count; classIndex++)
                AddClassSeries(chart, chartType, outcomeColumn, targets, classIndex);

            chart.Invalidate();
        }

        /// <summary>
        /// extends the scaled axis below zero for features with negative values
        /// </summary>
        private void ConfigureAxes(ChartArea area, bool hasNegativeValues)
        {
            ChartStyle.UseCategories(area.AxisX);
            if (ShowTotals)
            {
                // avoid crowding long numbers with extra ticks on high DPI displays
                area.AxisY.IntervalAutoMode = IntervalAutoMode.FixedCount;
                area.AxisY.LabelStyle.Format = "#,0.######";
            }
            else
            {
                area.AxisY.Minimum = hasNegativeValues ? -1 : 0;
                area.AxisY.Maximum = 1;
                area.AxisY.Interval = hasNegativeValues ? 0.25 : 0.20;
                area.AxisY.LabelStyle.Format = "P0";
            }
        }

        private sealed record TickSamples(string Percentage, string Total);

        // reserve the same width for both scales, including a possible minus sign,
        // fractional ticks for small totals and room for rounding up the top tick
        private static void ReserveAxisSpace(
            Chart chart, Axis axis, IReadOnlyList<BinaryFeatureStatistics> features, bool signed)
        {
            double largest = features.SelectMany(feature => feature.Groups).Max(group => Math.Abs(group.Total));
            int decimals = largest > 0 ? Math.Clamp(1 - (int)Math.Floor(Math.Log10(largest)), 0, 6) : 1;
            double sign = signed ? -1 : 1;
            axis.Tag = new TickSamples(sign.ToString("P0"), (sign * largest * 1.5).ToString($"N{decimals}"));
            chart.Customize -= MeasureBothScales;
            chart.Customize += MeasureBothScales;
        }

        // customize runs after tick generation and before automatic layout,
        // the chart measures these temporary labels with the same font and DPI as the real ticks
        private static void MeasureBothScales(object? sender, EventArgs e)
        {
            if (sender is not Chart chart || chart.ChartAreas.Count == 0)
                return;

            var axis = chart.ChartAreas[0].AxisY;
            var labels = axis.CustomLabels;
            if (axis.Tag is not TickSamples samples || labels.Count == 0 || labels[^1].Tag is TickSamples)
                return;

            var tick = labels[labels.Count / 2];
            Reserve(samples.Percentage);
            Reserve(samples.Total);

            void Reserve(string text) =>
                labels.Add(new CustomLabel(tick.FromPosition, tick.ToPosition, text, 0, LabelMarkStyle.None)
                {
                    ForeColor = Color.Transparent,
                    Tag = samples
                });
        }

        /// <summary>
        /// links each axis label to both classes, including zero-height bars
        /// </summary>
        private BinaryFeatureHover[] AddFeatureLabels(
            ChartArea area,
            IReadOnlyList<BinaryFeatureStatistics> features)
        {
            // center each label on the one-based feature index
            var targets = new BinaryFeatureHover[features.Count];
            for (int i = 0; i < features.Count; i++)
            {
                var feature = features[i];
                var (label, tooltip) = FeatureLabel(feature.Name);
                var pair = FeaturePair(i);
                targets[i] = new BinaryFeatureHover(tooltip, feature, pair.Light, pair.Dark, ShowTotals);

                area.AxisX.CustomLabels.Add(new CustomLabel(i + 0.5, i + 1.5, label, 0, LabelMarkStyle.None)
                {
                    Tag = targets[i],
                    ToolTip = $"{tooltip}\n{Describe(feature, 0)}\n{Describe(feature, 1)}"
                });
            }

            return targets;
        }

        /// <summary>
        /// plots one outcome in the same order as the feature labels
        /// </summary>
        private void AddClassSeries(
            Chart chart,
            SeriesChartType chartType,
            string outcomeColumn,
            IReadOnlyList<BinaryFeatureHover> targets,
            int classIndex)
        {
            string outcome = targets[0].Feature.Groups[classIndex].Outcome;
            bool light = classIndex == 0;
            string label = outcomeColumn.Length <= 16 ? outcomeColumn : "Outcome";
            var series = new Series($"Outcome {outcome}")
            {
                ChartType = chartType,
                // use neutral legend colors to identify the light and dark bars
                Color = light ? Color.FromArgb(197, 208, 221) : Color.FromArgb(55, 74, 95),
                LegendText = $"{label} {outcome}",
                YValueType = ChartValueType.Double
            };

            series["PointWidth"] = "0.76";
            for (int i = 0; i < targets.Count; i++)
            {
                var target = targets[i];
                var feature = target.Feature;
                var group = feature.Groups[classIndex];
                double? value = ShowTotals ? group.Total : feature.ScaledMean(classIndex);

                // keep the feature position without counting missing values as zero
                series.Points.Add(new DataPoint(i + 1, value ?? 0)
                {
                    IsEmpty = group.Count == 0,
                    Color = light ? target.Light : target.Dark,
                    // outline light bars against the grid
                    BorderColor = light ? target.Dark : Color.Empty,
                    BorderWidth = 1,
                    Tag = target,
                    ToolTip = $"{target.Title}\n{Describe(feature, classIndex)}"
                });
            }

            chart.Series.Add(series);
        }

        /// <summary>
        /// returns a compact label and a full name for the chart and preview columns
        /// </summary>
        public static (string Label, string ToolTip) FeatureLabel(string feature)
        {
            const int limit = 5;
            return feature switch
            {
                "Pregnancies" => ("Preg.", "Pregnancies"),
                "Glucose" => ("Gluc.", "Glucose"),
                "BloodPressure" => ("BP", "Blood pressure"),
                "SkinThickness" => ("Skin", "Skin thickness"),
                "Insulin" => ("Ins.", "Insulin"),
                "BMI" => ("BMI", "Body mass index"),
                "DiabetesPedigreeFunction" => ("DPF", "Diabetes pedigree function (DPF)"),
                _ => (feature.Length > limit ? feature[..(limit - 1)] + "…" : feature, feature)
            };
        }

        private static string Describe(BinaryFeatureStatistics feature, int index)
        {
            var group = feature.Groups[index];
            if (group.Count == 0)
                return $"{OutcomeName(group.Outcome)} has no valid measurements ({group.Omitted:N0} excluded).";

            string maximum = feature.HasNegativeValues ? "Max. absolute value (both classes)" : "Maximum across both classes";
            string text = $"{OutcomeName(group.Outcome)} ({group.Count:N0} valid)\n" +
                $"Mean {group.Mean:N2}    Total {group.Total:G9}\n" +
                $"{DataSetChartTypeProvider.ScaledMean} {feature.ScaledMean(index):P2}\n{maximum} {feature.MaximumMagnitude:G9}";
            if (group.Omitted > 0)
                text += $"\nMissing or invalid {group.Omitted:N0}";
            return text;
        }
    }

    /// <summary>
    /// shares the same comparison across the feature label and both bars
    /// </summary>
    public sealed record BinaryFeatureHover(
        string Title,
        BinaryFeatureStatistics Feature,
        Color Light,
        Color Dark,
        bool ShowTotals);
}
