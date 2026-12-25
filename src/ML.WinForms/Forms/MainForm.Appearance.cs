using System.Drawing.Drawing2D;
using ML.WinForms.Presentation;

namespace ML.WinForms
{
    public partial class MainForm
    {
        private readonly InterfaceFonts _fonts = new();
        private readonly InterfaceIcons _icons = new();
        private readonly Bitmap _programLogo = new(typeof(MainForm), "ProgramLogo.png");
        private Rectangle _logoBounds;

        private void ConfigureAppearance()
        {
            DoubleBuffered = true;
            Font = _fonts.Action;
            ForeColor = InterfaceTheme.Ink;
            BackColor = viewportPanel.BackColor = InterfaceTheme.Canvas;
            columnDividerPanel.BackColor = InterfaceTheme.Border;
            Panel[] panels =
            [
                canvasPanel,
                headerPanel,
                dataSetPanel,
                distributionPanel,
                trainingPanel,
                evaluationPanel
            ];
            foreach (var panel in panels)
                panel.BackColor = InterfaceTheme.Canvas;

            ConfigureLabels();
            ConfigureResultViews();
            ConfigureIcons();
            ConfigureActions();
            ConfigureAccessibility();
            ConfigureToolTips();
            dataSetGrid.ConfigureAppearance(_fonts, _featureColors);
        }

        private void ConfigureLabels()
        {
            programTitleLabel.Font = _fonts.Brand;
            programTitleLabel.ForeColor = InterfaceTheme.Paper;
            programTitleLabel.BackColor = InterfaceTheme.Heading;
            programTitleLabel.TextAlign = ContentAlignment.MiddleCenter;
            programTitleLabel.BorderStyle = BorderStyle.FixedSingle;
            programTitleLabel.Paint += DrawProgramLogo;
            programTitleLabel.Disposed += (_, _) => _programLogo.Dispose();

            Label[] titles = [modelTitleLabel, resultsTitleLabel, evaluationTitleLabel, metricsTitleLabel];
            foreach (var title in titles)
            {
                title.ForeColor = InterfaceTheme.Heading;
                title.Font = _fonts.Title;
            }

            foreach (var hint in new[] { dataSetHintLabel, resultsHintLabel })
            {
                hint.BackColor = InterfaceTheme.Paper;
                hint.ForeColor = InterfaceTheme.Heading;
                hint.Font = _fonts.Hint;
                hint.BorderStyle = BorderStyle.FixedSingle;
            }

            foreach (var field in new[] { fileNameLabel, dataSetInfoLabel })
            {
                field.BackColor = InterfaceTheme.Soft;
                field.ForeColor = InterfaceTheme.Ink;
                field.BorderStyle = BorderStyle.FixedSingle;
                field.TextAlign = ContentAlignment.MiddleLeft;
                field.Padding = new Padding(3, 0, 3, 0);
            }
        }

        private void DrawProgramLogo(object? sender, PaintEventArgs e)
        {
            if (!_logoBounds.IntersectsWith(e.ClipRectangle))
                return;

            using var background = new SolidBrush(InterfaceTheme.Accent);
            e.Graphics.FillRectangle(background, _logoBounds);
            e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            e.Graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
            e.Graphics.DrawImage(_programLogo, _logoBounds);
        }

        private void ConfigureResultViews()
        {
            modelSummaryView.ConfigureText(_fonts);
            chartExplanationView.ConfigureText(_fonts);
            modelMetricsTable.Font = _fonts.Heading;
            evaluationMetricsTable.Font = _fonts.Metric;
            modelMetricsTable.CaptionFont = _fonts.Caption;

            // disable built-in tooltips where the chart and table share a custom card
            modelMetricsTable.ShowCellToolTips = false;
            evaluationMetricsTable.ShowCellToolTips = false;
        }

        private void ConfigureActions()
        {
            // measure the content independently of the previous window size
            trainButton.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            trainButton.ImageAlign = trainButton.TextAlign = ContentAlignment.MiddleLeft;
            Button[] buttons = [openCsvButton, trainButton, resetButton, exitButton];
            foreach (var button in buttons)
            {
                button.UseVisualStyleBackColor = false;
                button.FlatStyle = FlatStyle.Flat;
                button.Cursor = Cursors.Hand;
                button.TextImageRelation = TextImageRelation.ImageBeforeText;
                button.DpiChangedAfterParent += (_, _) => StyleButton(button);
                StyleButton(button);
                button.EnabledChanged += (_, _) => StyleButton(button);
            }

            ComboBox[] menus = [modelComboBox, dataSetChartComboBox, evaluationChartComboBox, resultsViewComboBox];
            foreach (var menu in menus)
            {
                menu.Font = _fonts.Action;
                menu.ForeColor = InterfaceTheme.Heading;
                menu.BackColor = InterfaceTheme.Paper;
                menu.FlatStyle = FlatStyle.Flat;
                menu.DrawMode = DrawMode.OwnerDrawFixed;
                menu.DrawItem += DrawMenuItem;
                menu.DropDown += FitDropDown;
                menu.DpiChangedAfterParent += (_, _) => SizeMenuItems(menu);
                SizeMenuItems(menu);
            }
        }

        private void StyleButton(Button button)
        {
            bool action = button == openCsvButton || button == trainButton;
            bool cancel = (button == openCsvButton && IsLoading) ||
                (button == trainButton && _activeTraining != null);
            SetButtonIcon(button, cancel, action);
            var style = button.FlatAppearance;
            button.Font = action ? _fonts.ButtonBold : _fonts.Button;
            if (button.Enabled && action)
            {
                button.ForeColor = InterfaceTheme.Paper;
                button.BackColor = cancel ? InterfaceTheme.Danger : InterfaceTheme.Accent;
                style.BorderColor = cancel ? InterfaceTheme.DangerHover : InterfaceTheme.Heading;
                style.MouseOverBackColor = cancel ? InterfaceTheme.DangerHover : InterfaceTheme.ActionHover;
                style.MouseDownBackColor = style.BorderColor;
            }
            else
            {
                button.ForeColor = button == exitButton ? InterfaceTheme.Danger : InterfaceTheme.Heading;
                button.BackColor = button.Enabled ? InterfaceTheme.Paper : InterfaceTheme.Soft;
                style.BorderColor = InterfaceTheme.Border;
                style.MouseOverBackColor = InterfaceTheme.Selected;
                style.MouseDownBackColor = InterfaceTheme.Pressed;
            }
        }

        private ContextMenuStrip CreateActionMenu() => new(components)
        {
            Font = _fonts.Action,
            ShowImageMargin = false,
            BackColor = InterfaceTheme.Paper,
            ForeColor = InterfaceTheme.Ink
        };

        private void ConfigureAccessibility()
        {
            resultsViewComboBox.AccessibleName = "Model results";
            fileNameLabel.AccessibleName = "Selected CSV file";
            modelComboBox.AccessibleName = "Supported models";
            dataSetChartComboBox.AccessibleName = "Dataset chart";
            evaluationChartComboBox.AccessibleName = "Evaluation chart";
            modelMetricsTable.AccessibleName = ResultView.Metrics;
            evaluationMetricsTable.AccessibleName = "Performance metrics";
            modelSummaryView.Content.AccessibleName = "How the selected model works";
            chartExplanationView.AccessibleName = "How to read this chart";
            dataSetChart.AccessibleName = "Dataset distribution";
            evaluationChart.AccessibleName = "Evaluation results";
        }

        /// <summary>
        /// sizes and draws tooltips at the current display scale
        /// </summary>
        private void ConfigureToolTips()
        {
            controlToolTip.SetToolTip(resultsViewComboBox, "Choose a results view for the trained model.");
            controlToolTip.SetToolTip(resetButton, "Clear the dataset preview and all results. The CSV file stays unchanged.");
            controlToolTip.SetToolTip(dataSetInfoLabel, "Right-click for dataset details and available options.");

            const TextFormatFlags flags = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix;
            controlToolTip.OwnerDraw = true;
            controlToolTip.Popup += (_, e) =>
            {
                if (e.AssociatedControl == null)
                    return;

                var text = controlToolTip.GetToolTip(e.AssociatedControl);
                var available = new Size(LogicalToDeviceUnits(420), int.MaxValue);
                var extent = TextRenderer.MeasureText(text, _fonts.Small, available, flags);
                e.ToolTipSize = extent + LogicalToDeviceUnits(new Size(12, 8));
            };

            controlToolTip.Draw += (_, e) =>
            {
                bool contrast = SystemInformation.HighContrast;
                using var background = new SolidBrush(contrast ? SystemColors.Info : InterfaceTheme.Paper);
                using var frame = new Pen(contrast ? SystemColors.InfoText : InterfaceTheme.Border);
                e.Graphics.FillRectangle(background, e.Bounds);
                e.Graphics.DrawRectangle(frame, e.Bounds.X, e.Bounds.Y, e.Bounds.Width - 1, e.Bounds.Height - 1);
                var bounds = Rectangle.Inflate(e.Bounds, -LogicalToDeviceUnits(6), -LogicalToDeviceUnits(4));
                TextRenderer.DrawText(e.Graphics, e.ToolTipText, _fonts.Small, bounds,
                    contrast ? SystemColors.InfoText : InterfaceTheme.Ink, flags);
            };
        }

        private void ConfigureIcons()
        {
            modelMetricsTable.Icons = evaluationMetricsTable.Icons = _icons;
            modelSummaryView.Content.Icons = chartExplanationView.Icons = _icons;
            foreach (var label in new[] { modelTitleLabel, resultsTitleLabel, evaluationTitleLabel, metricsTitleLabel })
            {
                label.Paint += DrawSectionIcon;
                label.DpiChangedAfterParent += (_, _) => ReserveIconSpace(label);
                ReserveIconSpace(label);
            }

            static void ReserveIconSpace(Label label) =>
                label.Padding = new Padding(label.LogicalToDeviceUnits(23), 0, 0, 0);
        }

        private void DrawSectionIcon(object? sender, PaintEventArgs e)
        {
            if (sender is not Label label || label.Text.Length == 0)
                return;

            var id = label == modelTitleLabel ? IconId.Models :
                label == evaluationTitleLabel ? IconId.Performance :
                label == metricsTitleLabel ? IconId.Scores :
                label.Text == ResultView.Metrics ? IconId.Metrics : IconId.Training;
            int side = label.LogicalToDeviceUnits(18);
            e.Graphics.DrawImageUnscaled(_icons.Get(id, side), 0, (label.ClientSize.Height - side) / 2);
        }

        private void SetButtonIcon(Button button, bool cancel, bool primary)
        {
            var id = cancel ? IconId.CancelTraining :
                button == openCsvButton ? IconId.OpenCsv :
                button == trainButton ? IconId.TrainModel :
                button == exitButton ? IconId.Exit : IconId.Reset;
            int gap = button.LogicalToDeviceUnits(button == trainButton ? 3 : id == IconId.OpenCsv ? 4 : 0);
            if (button == openCsvButton)
                button.Padding = new Padding(gap, 0, 0, 0);

            button.Image = _icons.Get(id, button.LogicalToDeviceUnits(18),
                onBlue: primary && button.Enabled,
                tint: button == exitButton ? InterfaceTheme.Danger : null,
                trailingSpace: gap);
        }

        private static void SizeMenuItems(ComboBox menu)
        {
            menu.ItemHeight = Math.Max(menu.Font.Height, menu.LogicalToDeviceUnits(21));
        }

        private static void FitDropDown(object? sender, EventArgs e)
        {
            if (sender is not ComboBox menu)
                return;

            int width = menu.Width;
            foreach (var item in menu.Items)
            {
                int text = TextRenderer.MeasureText(menu.GetItemText(item), menu.Font).Width;
                width = Math.Max(width, text + menu.LogicalToDeviceUnits(48));
            }
            menu.DropDownWidth = width;
        }

        private void DrawMenuItem(object? sender, DrawItemEventArgs e)
        {
            if (sender is not ComboBox menu)
                return;

            e.DrawBackground();
            if (e.Index < 0 || e.Index >= menu.Items.Count)
                return;

            string text = menu.GetItemText(menu.Items[e.Index]) ?? "";
            bool selected = e.State.HasFlag(DrawItemState.Selected);
            Color foreground = menu.Enabled ? e.ForeColor : SystemColors.GrayText;
            int gap = menu.LogicalToDeviceUnits(4);
            var bounds = Rectangle.Inflate(e.Bounds, -gap, 0);
            int side = Math.Min(menu.LogicalToDeviceUnits(17), bounds.Height);
            const TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;

            // keep the full label when the closed selector has little space
            if (side > 0 && bounds.Width >= side + gap +
                TextRenderer.MeasureText(e.Graphics, text, menu.Font, Size.Empty, flags).Width)
            {
                Color? tint = !menu.Enabled || selected || SystemInformation.HighContrast ? foreground : null;
                var id = menu.Items[e.Index] is ResultView view ? InterfaceIcons.ForMetric(view.Id) : InterfaceIcons.ForMenu(text);
                var icon = _icons.Get(id, side, onBlue: selected, tint: tint);
                e.Graphics.DrawImageUnscaled(icon, bounds.Left, bounds.Top + (bounds.Height - side) / 2);
                bounds.X += side + gap;
                bounds.Width -= side + gap;
            }
            TextRenderer.DrawText(e.Graphics, text, menu.Font, bounds, foreground, flags);
            e.DrawFocusRectangle();
        }
    }
}
