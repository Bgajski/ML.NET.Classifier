using System.Windows.Forms.DataVisualization.Charting;
using ML.WinForms.Presentation;

namespace ML.WinForms
{
    partial class MainForm
    {
        private System.ComponentModel.IContainer components = null;

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                components?.Dispose();

            base.Dispose(disposing);

            if (disposing)
            {
                _icons.Dispose();
                _fonts.Dispose();
            }
        }

        #region Windows Form Designer generated code

        private void InitializeComponent()
        {
            components = new System.ComponentModel.Container();
            controlToolTip = new ToolTip(components);
            viewportPanel = new Panel();
            canvasPanel = new Panel();
            columnDividerPanel = new Panel();
            headerPanel = new Panel();
            trainingProgressBar = new ProgressBar();
            programTitleLabel = new Label();
            openCsvButton = new Button();
            fileNameLabel = new Label();
            resetButton = new Button();
            exitButton = new Button();
            dataSetPanel = new Panel();
            metricsTitleLabel = new Label();
            dataSetInfoLabel = new Label();
            dataSetHintLabel = new Label();
            dataSetGrid = new PreviewGrid();
            distributionPanel = new Panel();
            dataSetChartComboBox = new ComboBox();
            dataSetChart = new Chart();
            trainingPanel = new Panel();
            modelTitleLabel = new Label();
            modelComboBox = new ComboBox();
            trainButton = new Button();
            modelSummaryView = new ModelSummaryView();
            resultsTitleLabel = new Label();
            resultsViewComboBox = new ComboBox();
            resultsHintLabel = new Label();
            modelMetricsTable = new MetricTable();
            evaluationPanel = new Panel();
            evaluationTitleLabel = new Label();
            evaluationChartComboBox = new ComboBox();
            evaluationChart = new Chart();
            chartExplanationFrame = new Panel();
            chartExplanationView = new ExplanationView();
            evaluationMetricsTable = new MetricTable();
            viewportPanel.SuspendLayout();
            canvasPanel.SuspendLayout();
            headerPanel.SuspendLayout();
            dataSetPanel.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)dataSetGrid).BeginInit();
            distributionPanel.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)dataSetChart).BeginInit();
            trainingPanel.SuspendLayout();
            evaluationPanel.SuspendLayout();
            chartExplanationFrame.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)evaluationChart).BeginInit();
            SuspendLayout();
            // viewportPanel
            viewportPanel.AutoScroll = true;
            viewportPanel.Dock = DockStyle.Fill;
            viewportPanel.Controls.Add(canvasPanel);
            viewportPanel.Location = new Point(0, 0);
            viewportPanel.Name = "viewportPanel";
            viewportPanel.Size = new Size(1539, 840);
            viewportPanel.TabIndex = 0;
            // canvasPanel
            canvasPanel.BackColor = InterfaceTheme.Canvas;
            canvasPanel.Controls.Add(trainingProgressBar);
            canvasPanel.Controls.Add(columnDividerPanel);
            canvasPanel.Controls.Add(headerPanel);
            canvasPanel.Controls.Add(dataSetPanel);
            canvasPanel.Controls.Add(distributionPanel);
            canvasPanel.Controls.Add(trainingPanel);
            canvasPanel.Controls.Add(evaluationPanel);
            canvasPanel.Location = new Point(0, 0);
            canvasPanel.Name = "canvasPanel";
            canvasPanel.Size = new Size(1539, 840);
            canvasPanel.TabIndex = 0;
            // columnDividerPanel
            columnDividerPanel.BackColor = InterfaceTheme.Border;
            columnDividerPanel.Location = new Point(679, 0);
            columnDividerPanel.Name = "columnDividerPanel";
            columnDividerPanel.Size = new Size(2, 840);
            // headerPanel
            headerPanel.BackColor = InterfaceTheme.Canvas;
            headerPanel.Controls.Add(programTitleLabel);
            headerPanel.Controls.Add(openCsvButton);
            headerPanel.Controls.Add(fileNameLabel);
            headerPanel.Controls.Add(resetButton);
            headerPanel.Controls.Add(exitButton);
            headerPanel.Location = new Point(12, 12);
            headerPanel.Name = "headerPanel";
            headerPanel.Size = new Size(655, 65);
            headerPanel.TabIndex = 0;
            // trainingProgressBar
            trainingProgressBar.AccessibleName = "Training in progress";
            trainingProgressBar.Location = new Point(0, 0);
            trainingProgressBar.MarqueeAnimationSpeed = 0;
            trainingProgressBar.Name = "trainingProgressBar";
            trainingProgressBar.Size = new Size(1539, 5);
            trainingProgressBar.Style = ProgressBarStyle.Marquee;
            trainingProgressBar.TabStop = false;
            trainingProgressBar.Visible = false;
            // programTitleLabel
            programTitleLabel.AutoEllipsis = true;
            programTitleLabel.TextAlign = ContentAlignment.MiddleLeft;
            programTitleLabel.Location = new Point(0, 0);
            programTitleLabel.Name = "programTitleLabel";
            programTitleLabel.Size = new Size(483, 29);
            programTitleLabel.TabIndex = 0;
            programTitleLabel.Text = "ML.NET.Classifier: Training and Evaluating Models";
            // openCsvButton
            openCsvButton.AccessibleName = "Open CSV";
            openCsvButton.Location = new Point(0, 36);
            openCsvButton.Name = "openCsvButton";
            openCsvButton.Size = new Size(88, 29);
            openCsvButton.TabIndex = 1;
            openCsvButton.Text = "CSV";
            // fileNameLabel
            fileNameLabel.AutoEllipsis = true;
            fileNameLabel.TextAlign = ContentAlignment.MiddleLeft;
            fileNameLabel.Location = new Point(94, 36);
            fileNameLabel.Name = "fileNameLabel";
            fileNameLabel.Size = new Size(389, 29);
            fileNameLabel.TabIndex = 2;
            // resetButton
            resetButton.ImageAlign = ContentAlignment.MiddleLeft;
            resetButton.Location = new Point(489, 36);
            resetButton.Name = "resetButton";
            resetButton.Padding = new Padding(5, 0, 0, 0);
            resetButton.Size = new Size(166, 29);
            resetButton.TabIndex = 3;
            resetButton.Text = "Reset session";
            resetButton.TextAlign = ContentAlignment.MiddleLeft;
            // exitButton
            exitButton.ImageAlign = ContentAlignment.MiddleLeft;
            exitButton.Location = new Point(489, 0);
            exitButton.Name = "exitButton";
            exitButton.Padding = new Padding(5, 0, 0, 0);
            exitButton.Size = new Size(166, 29);
            exitButton.TabIndex = 4;
            exitButton.Text = "Exit program";
            exitButton.TextAlign = ContentAlignment.MiddleLeft;
            // dataSetPanel
            dataSetPanel.BackColor = InterfaceTheme.Canvas;
            dataSetPanel.Controls.Add(dataSetHintLabel);
            dataSetPanel.Controls.Add(dataSetGrid);
            dataSetPanel.Location = new Point(12, 83);
            dataSetPanel.Name = "dataSetPanel";
            dataSetPanel.Size = new Size(655, 212);
            dataSetPanel.TabIndex = 1;
            // metricsTitleLabel
            metricsTitleLabel.AutoEllipsis = true;
            metricsTitleLabel.TextAlign = ContentAlignment.MiddleLeft;
            metricsTitleLabel.Location = new Point(542, 330);
            metricsTitleLabel.Name = "metricsTitleLabel";
            metricsTitleLabel.Size = new Size(292, 29);
            metricsTitleLabel.TabIndex = 0;
            metricsTitleLabel.Text = "Performance metrics";
            // dataSetInfoLabel
            dataSetInfoLabel.TextAlign = ContentAlignment.MiddleRight;
            dataSetInfoLabel.Location = new Point(241, 0);
            dataSetInfoLabel.Name = "dataSetInfoLabel";
            dataSetInfoLabel.Size = new Size(414, 29);
            dataSetInfoLabel.TabIndex = 1;
            // dataSetHintLabel
            dataSetHintLabel.AutoEllipsis = true;
            dataSetHintLabel.TextAlign = ContentAlignment.MiddleCenter;
            dataSetHintLabel.Location = new Point(0, 0);
            dataSetHintLabel.Name = "dataSetHintLabel";
            dataSetHintLabel.Size = new Size(655, 212);
            dataSetHintLabel.TabIndex = 2;
            // dataSetGrid
            dataSetGrid.Location = new Point(0, 0);
            dataSetGrid.Name = "dataSetGrid";
            dataSetGrid.Size = new Size(655, 212);
            dataSetGrid.TabIndex = 3;
            // distributionPanel
            distributionPanel.BackColor = InterfaceTheme.Canvas;
            distributionPanel.Controls.Add(dataSetInfoLabel);
            distributionPanel.Controls.Add(dataSetChartComboBox);
            distributionPanel.Controls.Add(dataSetChart);
            distributionPanel.Location = new Point(12, 301);
            distributionPanel.Name = "distributionPanel";
            distributionPanel.Size = new Size(655, 527);
            distributionPanel.TabIndex = 2;
            // dataSetChartComboBox
            dataSetChartComboBox.DropDownStyle = ComboBoxStyle.DropDownList;
            dataSetChartComboBox.Location = new Point(0, 2);
            dataSetChartComboBox.Name = "dataSetChartComboBox";
            dataSetChartComboBox.Size = new Size(235, 25);
            dataSetChartComboBox.TabIndex = 1;
            // dataSetChart
            dataSetChart.Location = new Point(0, 34);
            dataSetChart.Name = "dataSetChart";
            dataSetChart.Size = new Size(655, 493);
            dataSetChart.TabIndex = 3;
            // trainingPanel
            trainingPanel.BackColor = InterfaceTheme.Canvas;
            trainingPanel.Controls.Add(modelTitleLabel);
            trainingPanel.Controls.Add(modelComboBox);
            trainingPanel.Controls.Add(trainButton);
            trainingPanel.Controls.Add(modelSummaryView);
            trainingPanel.Controls.Add(resultsViewComboBox);
            trainingPanel.Controls.Add(resultsTitleLabel);
            trainingPanel.Controls.Add(resultsHintLabel);
            trainingPanel.Controls.Add(modelMetricsTable);
            trainingPanel.Location = new Point(693, 12);
            trainingPanel.Name = "trainingPanel";
            trainingPanel.Size = new Size(834, 283);
            trainingPanel.TabIndex = 3;
            // modelTitleLabel
            modelTitleLabel.AutoEllipsis = true;
            modelTitleLabel.TextAlign = ContentAlignment.MiddleLeft;
            modelTitleLabel.Location = new Point(0, 0);
            modelTitleLabel.Name = "modelTitleLabel";
            modelTitleLabel.Size = new Size(155, 29);
            modelTitleLabel.TabIndex = 0;
            modelTitleLabel.Text = "Supported models";
            // modelComboBox
            modelComboBox.DropDownStyle = ComboBoxStyle.DropDownList;
            modelComboBox.Location = new Point(155, 2);
            modelComboBox.Name = "modelComboBox";
            modelComboBox.Size = new Size(222, 25);
            modelComboBox.TabIndex = 1;
            // trainButton
            trainButton.Location = new Point(383, 0);
            trainButton.Name = "trainButton";
            trainButton.Size = new Size(149, 29);
            trainButton.TabIndex = 2;
            trainButton.Text = "Train the model";
            // modelSummaryView
            modelSummaryView.Location = new Point(0, 34);
            modelSummaryView.Name = "modelSummaryView";
            modelSummaryView.Size = new Size(532, 249);
            modelSummaryView.TabIndex = 3;
            // resultsTitleLabel
            resultsTitleLabel.AutoEllipsis = true;
            resultsTitleLabel.TextAlign = ContentAlignment.MiddleLeft;
            resultsTitleLabel.Location = new Point(542, 0);
            resultsTitleLabel.Name = "resultsTitleLabel";
            resultsTitleLabel.Size = new Size(292, 29);
            resultsTitleLabel.TabIndex = 5;
            resultsTitleLabel.Visible = false;
            // resultsViewComboBox
            resultsViewComboBox.Name = "resultsViewComboBox";
            resultsViewComboBox.DropDownStyle = ComboBoxStyle.DropDownList;
            resultsViewComboBox.Location = new Point(542, 0);
            resultsViewComboBox.Size = new Size(292, 29);
            resultsViewComboBox.Visible = false;
            resultsViewComboBox.TabIndex = 4;
            // resultsHintLabel
            resultsHintLabel.AutoEllipsis = true;
            resultsHintLabel.TextAlign = ContentAlignment.MiddleCenter;
            resultsHintLabel.Location = new Point(542, 34);
            resultsHintLabel.Name = "resultsHintLabel";
            resultsHintLabel.Size = new Size(292, 249);
            resultsHintLabel.TabIndex = 6;
            // modelMetricsTable
            modelMetricsTable.Location = new Point(542, 34);
            modelMetricsTable.Name = "modelMetricsTable";
            modelMetricsTable.Size = new Size(292, 249);
            modelMetricsTable.TabIndex = 7;
            // evaluationPanel
            evaluationPanel.BackColor = InterfaceTheme.Canvas;
            evaluationPanel.Controls.Add(metricsTitleLabel);
            evaluationPanel.Controls.Add(evaluationTitleLabel);
            evaluationPanel.Controls.Add(evaluationChartComboBox);
            evaluationPanel.Controls.Add(evaluationChart);
            evaluationPanel.Controls.Add(chartExplanationFrame);
            evaluationPanel.Controls.Add(evaluationMetricsTable);
            evaluationPanel.Location = new Point(693, 301);
            evaluationPanel.Name = "evaluationPanel";
            evaluationPanel.Size = new Size(834, 527);
            evaluationPanel.TabIndex = 4;
            // evaluationTitleLabel
            evaluationTitleLabel.AutoEllipsis = true;
            evaluationTitleLabel.TextAlign = ContentAlignment.MiddleLeft;
            evaluationTitleLabel.Location = new Point(542, 0);
            evaluationTitleLabel.Name = "evaluationTitleLabel";
            evaluationTitleLabel.Size = new Size(292, 29);
            evaluationTitleLabel.TabIndex = 0;
            evaluationTitleLabel.Text = "Model performance";
            evaluationTitleLabel.Visible = false;
            // evaluationChartComboBox
            evaluationChartComboBox.DropDownStyle = ComboBoxStyle.DropDownList;
            evaluationChartComboBox.Location = new Point(0, 2);
            evaluationChartComboBox.Name = "evaluationChartComboBox";
            evaluationChartComboBox.Size = new Size(532, 25);
            evaluationChartComboBox.TabIndex = 1;
            // evaluationChart
            evaluationChart.Location = new Point(0, 34);
            evaluationChart.Name = "evaluationChart";
            evaluationChart.Size = new Size(532, 493);
            evaluationChart.TabIndex = 3;
            // chartExplanationFrame
            chartExplanationFrame.BackColor = InterfaceTheme.Border;
            chartExplanationFrame.Controls.Add(chartExplanationView);
            chartExplanationFrame.Location = new Point(542, 34);
            chartExplanationFrame.Name = "chartExplanationFrame";
            chartExplanationFrame.Padding = new Padding(1);
            chartExplanationFrame.Size = new Size(292, 295);
            chartExplanationFrame.TabIndex = 5;
            // chartExplanationView
            chartExplanationView.BorderStyle = BorderStyle.None;
            chartExplanationView.Dock = DockStyle.Fill;
            chartExplanationView.Location = new Point(1, 1);
            chartExplanationView.Name = "chartExplanationView";
            chartExplanationView.Size = new Size(290, 293);
            chartExplanationView.TabIndex = 0;
            // evaluationMetricsTable
            evaluationMetricsTable.Location = new Point(542, 359);
            evaluationMetricsTable.Name = "evaluationMetricsTable";
            evaluationMetricsTable.Size = new Size(292, 168);
            evaluationMetricsTable.TabIndex = 6;
            // MainForm
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(1539, 840);
            Controls.Add(viewportPanel);
            Name = "MainForm";
            StartPosition = FormStartPosition.CenterScreen;
            Text = "ML.NET.Classifier";
            ((System.ComponentModel.ISupportInitialize)evaluationChart).EndInit();
            chartExplanationFrame.ResumeLayout(false);
            evaluationPanel.ResumeLayout(false);
            trainingPanel.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)dataSetChart).EndInit();
            distributionPanel.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)dataSetGrid).EndInit();
            dataSetPanel.ResumeLayout(false);
            headerPanel.ResumeLayout(false);
            canvasPanel.ResumeLayout(false);
            viewportPanel.ResumeLayout(false);
            ResumeLayout(false);
        }

        #endregion

        private ToolTip controlToolTip;
        private Panel viewportPanel;
        private Panel canvasPanel;
        private Panel columnDividerPanel;
        private Panel headerPanel;
        private ProgressBar trainingProgressBar;
        private Label programTitleLabel;
        private Button openCsvButton;
        private Label fileNameLabel;
        private Button resetButton;
        private Button exitButton;
        private Panel dataSetPanel;
        private Label metricsTitleLabel;
        private Label dataSetInfoLabel;
        private Label dataSetHintLabel;
        private PreviewGrid dataSetGrid;
        private Panel distributionPanel;
        private ComboBox dataSetChartComboBox;
        private Chart dataSetChart;
        private Panel trainingPanel;
        private Label modelTitleLabel;
        private ComboBox modelComboBox;
        private Button trainButton;
        private ModelSummaryView modelSummaryView;
        private Label resultsTitleLabel;
        private ComboBox resultsViewComboBox;
        private Label resultsHintLabel;
        private MetricTable modelMetricsTable;
        private Panel evaluationPanel;
        private Label evaluationTitleLabel;
        private ComboBox evaluationChartComboBox;
        private Chart evaluationChart;
        private Panel chartExplanationFrame;
        private ExplanationView chartExplanationView;
        private MetricTable evaluationMetricsTable;
    }
}
