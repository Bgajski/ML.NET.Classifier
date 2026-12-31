<h1><img src="./src/ML.WinForms/Visuals/Icons/vsite-logo.png" width="80" alt="" align="absmiddle"> ML.NET.Classifier</h1>

## 🧾 Overview

ML.NET.Classifier is a Windows Forms application built with ML.NET for exploring numeric binary classification and SMS spam detection using real datasets. It brings data preparation, model training, and visual performance evaluation into one workspace.

- Load and preprocess CSV datasets for numeric or text classification.
- Train and compare classification models.
- Inspect predictions and evaluate performance using key metrics.
- Visualize results through ROC curves, precision-recall curves, confusion matrices, and cumulative gains charts.

[Build overview](#build-overview) · [Application preview](#application-preview) · [Getting started](#getting-started) · [Results](#evaluation-results) · [Charts and metrics](#understanding-the-results) · [Implementation](#implementation-details) · [Project structure](#project-structure)

<a id="features"></a>

## ✨ Features

- 🤖 **Four classifiers** - Logistic Regression, Averaged Perceptron, FastForest, and Naive Bayes for numeric and text classification tasks.
- 🔀 **Two workflows** - numeric binary classification and text classification, with included diabetes and SMS datasets for training and evaluating classification models.
- 🎯 **Data preparation** - repeatable splits that preserve class proportions as closely as possible, with a separate test set for evaluating performance on previously unseen data.
- 🧹 **Preprocessing** - median replacement for missing values, numeric scaling, class weights and text features extracted from individual words and character sequences.
- 📊 **Cross-validation** - F1 scores for each fold, threshold selection based on validation predictions, and probability calibration results where available for the selected classifier.
- 📈 **Visual evaluation** - ROC/AUC, precision-recall curves, confusion matrices, and cumulative gains for ham and spam across different proportions of ranked messages.
- 🔍 **Feature importance** - changes in F1 or log loss after shuffling individual measurements or text patterns to estimate their contribution to model performance.
- 🧩 **Modularity** - separate projects for data loading, preparation, model training, evaluation, visualization, and the desktop interface, allowing each component to be maintained independently.

<a id="build-overview"></a>

## 🛠️ Build overview

### 🧹 Preparing the data

- Numeric data is split into training and test sets while preserving class proportions. Missing values are replaced with training medians. Scaling parameters and any class weights are calculated from the training data to prevent information leakage from the test set.
- Text data is read with CsvHelper, cleaned, checked for conflicting labels, and deduplicated before splitting. Variations of the same SMS template stay together to reduce overlap between training and test sets. Text features are learned from training data only.

### 🤖 Training and evaluation

- Logistic Regression and Averaged Perceptron classify numeric data. Logistic Regression also uses class weights to account for differences in class frequency.
- For text classification FastForest combines multiple decision trees, Naive Bayes uses oversampling to balance the training classes.
- Both included datasets use five-fold cross-validation. The model trains on four groups and predicts the fifth in turn. This gives each training example a prediction from a model that has not seen it. The application uses these predictions to select a threshold before fitting the model.

### 📈 Displaying the results

- Dataset charts show scaled means and feature totals for numeric data or the share of messages in each class for text data, making differences between classes easier to identify.
- The confusion matrix shows which classes the model predicted correctly and which it confused. ROC and precision-recall curves show how performance changes across thresholds. Cumulative gains show how quickly the SMS models find ham or spam.
- Model performance explains the selected chart. Hovering over a metric, bar, or curve point shows the figures behind it and what they mean for the selected model.

<a id="application-preview"></a>

## 🧩 Application preview

### Binary classification

![Logistic Regression on the diabetes dataset, showing scaled means and the ROC curve with an AUC of 0.8230](./docs/images/binary_classification_roc.png)

### Text classification

![FastForest on the SMS dataset, showing the distribution of ham and spam and the cumulative gains chart](./docs/images/textual_classification_cumulative_gains.png)

<a id="getting-started"></a>

## 🚀 Getting started

### 🛠️ Requirements

- Windows with the .NET 8 SDK and the .NET 8 Desktop Runtime.
- Visual Studio 2022 with the .NET desktop development workload or VS Code with C# Dev Kit is optional.

### ▶️ Build and run

Open PowerShell in the folder containing [`ML.NET.Classifier.sln`](./ML.NET.Classifier.sln) and run the following commands.

```powershell
dotnet restore ML.NET.Classifier.sln
dotnet build ML.NET.Classifier.sln --configuration Release --no-restore
dotnet run --project src/ML.WinForms/ML.WinForms.csproj --configuration Release --no-build
```

All six projects use [`NuGet.config`](./NuGet.config) to restore packages from `nuget.org`. The configuration clears inherited package sources so the solution can be restored without a local package feed.

[`Directory.Build.props`](./Directory.Build.props) defines the shared build settings. The .NET SDK groups compiled files in `artifacts/bin/` and intermediate files in `artifacts/obj/` by project and configuration.

### 🧪 Try the included datasets

1. Click **CSV** and open a file from [`docs/datasets`](./docs/datasets).
2. Review the detected data and classification type. Hover over a bar or pie slice to inspect the values for each class and compare them across the loaded dataset.
3. Select a compatible algorithm and click Train the model.
4. Inspect the metrics and select an available chart. The results menu also includes validation, F1 by fold, calibration and feature importance.
5. Train the other algorithm on the same dataset to compare results.

Editing the preview updates the dataset chart. Training and testing use the original data. Right-click either chart to copy it or save it as a PNG.

| Local CSV file | Task | Models |
| --- | --- | --- |
| [`diabetes_bin.csv`](./docs/datasets/diabetes_bin.csv) | Predict the binary `Outcome` label from numeric features | Logistic Regression, Averaged Perceptron |
| [`spam_txt.csv`](./docs/datasets/spam_txt.csv) | Classify SMS messages as `ham` or `spam` | FastForest, Naive Bayes |

<a id="evaluation-results"></a>

## 📊 Evaluation results

For each included dataset, both models were evaluated on the same test set. The [validation results](#fold-validation-results) are reported separately.

### Numeric classification - diabetes

Here, the positive class is `Outcome = 1` and the negative class is `Outcome = 0`. Of the 768 records, 614 were used for training and validation. The 154 test records include 54 positive and 100 negative cases.

| Metric | Logistic Regression | Averaged Perceptron |
| --- | ---: | ---: |
| Accuracy | 72.08% | 68.18% |
| Precision / PPV | 58.73% | 53.16% |
| Recall / TPR | 68.52% | 77.78% |
| Negative predictive value / NPV | 81.32% | 84.00% |
| Specificity / TNR | 74.00% | 63.00% |
| F1 score | 63.25% | 63.16% |
| ROC AUC | 0.8230 | 0.8202 |
| Average precision | 66.55% | 67.03% |

| Model | TN | FP | FN | TP |
| --- | ---: | ---: | ---: | ---: |
| Logistic Regression | 74 | 26 | 17 | 37 |
| Averaged Perceptron | 63 | 37 | 12 | 42 |

**Reading the comparison** - Logistic Regression correctly classified 111 of 154 records. Averaged Perceptron found five more positive cases, but also raised 11 more false alarms. Its higher recall and lower precision left the two F1 scores just 0.09 percentage points apart.

This dataset is used as a classification example. These results do not establish clinical suitability.

### Text classification - SMS spam detection

The pie chart shows all 5,572 messages in the original CSV. Removing 414 duplicates left 5,158 messages for training and testing. Hovering over a slice shows the counts for that class before and after the split.

| Class | Original messages | Duplicates omitted | Unique messages | Training set | Test set |
| --- | ---: | ---: | ---: | ---: | ---: |
| Ham | 4,825 | 309 | 4,516 | 3,613 | 903 |
| Spam | 747 | 105 | 642 | 514 | 128 |
| Total | 5,572 | 414 | 5,158 | 4,127 | 1,031 |

The 1,031 test messages include 903 ham (legitimate messages) and 128 spam. Simply predicting ham for every message would achieve 87.58% accuracy while missing all 128 spam messages.

| Metric | FastForest | Naive Bayes |
| --- | ---: | ---: |
| Macro accuracy | 92.97% | 95.98% |
| Micro accuracy | 98.25% | 98.84% |
| Log loss | 0.0712 | 0.0430 |
| Spam precision | 100.00% | 98.33% |
| Spam recall | 85.94% | 92.19% |
| Spam F1 score | 92.44% | 95.16% |
| Average precision | 96.70% | 98.75% |

**Reading the comparison** - FastForest detected 110 spam messages without flagging any legitimate messages. Naive Bayes detected eight more spam messages and flagged two legitimate messages. It made 12 errors in total, compared with 18 for FastForest.

#### Confusion matrices

Rows show the **actual labels**. Columns show the **predicted labels**. The diagonal cells count correct predictions. Dividing their sum by the total number of messages gives micro accuracy.

| FastForest | Predicted ham | Predicted spam |
| --- | ---: | ---: |
| Actual ham | 903 | 0 |
| Actual spam | 18 | 110 |

| Naive Bayes | Predicted ham | Predicted spam |
| --- | ---: | ---: |
| Actual ham | 901 | 2 |
| Actual spam | 10 | 118 |

With spam as the target class, a **false positive (FP)** is a genuine message flagged as spam. A **false negative (FN)** is spam accepted as ham. For Naive Bayes, the diagonal contains 901 true negatives (TN) and 118 true positives (TP), giving `(901 + 118) / 1,031 = 98.84%` accuracy.

#### Precision and recall for ham and spam

Precision uses the predicted column total. Recall uses the actual row total. Both use the same number of correct predictions for the class.

| Metric | Calculation | FastForest | Naive Bayes |
| --- | --- | ---: | ---: |
| Ham precision (NPV) | `TN / (TN + FN)` | 98.05% | 98.90% |
| Ham recall (TNR) | `TN / (TN + FP)` | 100.00% | 99.78% |
| Spam precision (PPV) | `TP / (TP + FP)` | 100.00% | 98.33% |
| Spam recall (TPR) | `TP / (TP + FN)` | 85.94% | 92.19% |

FastForest had **100.00% ham recall** and **100.00% spam precision** for the same reason. It flagged no genuine messages as spam. The 18 spam messages it missed reduced spam recall and ham precision.

<a id="fold-validation-results"></a>

### Validation results

**Mean F1** averages the scores across the five folds at the reference threshold. The **F1 standard deviation** is expressed in percentage points (pp). Smaller values indicate more consistent performance across folds.

| Model | Mean F1 | F1 std. dev. | Reference threshold | Selected threshold |
| --- | ---: | ---: | ---: | ---: |
| Logistic Regression | 67.75% | 6.52 pp | 0.5 | 0.5 |
| Averaged Perceptron | 63.63% | 6.24 pp | 0.0 | -2.4666252 |
| FastForest | 92.52% | 2.66 pp | 0.5 | 0.98888403 |
| Naive Bayes | 94.86% | 2.37 pp | 0.5 | 0.12667803 |

Averaged Perceptron applies its threshold to a raw score. The other three models apply theirs to probabilities.

Both SMS models reached the **99% spam precision target** during validation. On the test set, two of the 120 messages flagged by Naive Bayes were genuine, bringing its spam precision to 98.33%.

<a id="understanding-the-results"></a>

## 🔎 Understanding the results

### Classification metrics

For binary metrics, first identify which class counts as positive. TP means true positive, TN means true negative, FP means false positive, and FN means false negative.

| Metric | Calculation or meaning |
| --- | --- |
| Accuracy | `(TP + TN) / (TP + TN + FP + FN)` |
| Precision / PPV | `TP / (TP + FP)` - how often a positive prediction is correct |
| Recall / TPR | `TP / (TP + FN)` - proportion of actual positives detected |
| F1 score | `2 × TP / (2 × TP + FP + FN)` - harmonic mean of precision and recall |
| NPV | `TN / (TN + FN)` - how often a negative prediction is correct |
| Specificity / TNR | `TN / (TN + FP)` - proportion of actual negatives correctly classified as negative |
| FPR | `FP / (FP + TN)` - proportion of actual negatives incorrectly flagged |
| Macro accuracy | Average recall across classes, giving each class equal weight |
| Micro accuracy | Overall proportion of correctly classified examples |
| Log loss | Mean negative log probability of the actual class. Assigning very little probability to the correct class incurs a large penalty. |

Precision is also called PPV. Recall is also called TPR. For Logistic Regression, the same 37 correctly detected positives appear in both calculations. Dividing by the 63 positive predictions gives **58.73% precision**. Dividing by the 54 actual positives gives **68.52% recall**.

### Confidence intervals

The **95% confidence intervals** describe uncertainty due to the size and composition of the test sample. 

### Probability calibration

Calibration compares predicted probabilities with observed rates across the five validation folds. The target is `Outcome = 1` for diabetes and `spam` for SMS. Averaged Perceptron produces a raw score, so the application omits its calibration view.

| Model | Brier score | Mean gap (ECE) |
| --- | ---: | ---: |
| Logistic Regression | 0.1656 | 9.89 pp |
| FastForest | 0.0146 | 1.27 pp |
| Naive Bayes | 0.0091 | 0.76 pp |

- **Brier score** averages the squared difference between the predicted probability and the actual outcome (0 or 1). Lower values indicate smaller probability errors. Squaring gives greater weight to larger errors.
- **Mean gap (ECE)** measures the average absolute difference between predicted and observed rates across five probability bands. Weighting each band by its size gives each record equal weight.

For example, Logistic Regression assigned an average probability of **69.96%** to the 76 validation records in the 60%-80% band. Of those records, 38 were positive. The observed rate was **50.00%**, so the model overestimated the positive rate in that band by **19.96 pp**.

### ROC curve and AUC

The ROC curve plots **false positive rate on the X-axis** against **true positive rate on the Y-axis** as the decision threshold changes.

- Curves closer to the upper left corner indicate stronger separation.
- The diagonal shows the expected performance of random ranking.
- AUC summarizes how well the model ranks positive examples above negative ones. A value of `1.0` means perfect separation on the evaluated data. Random ranking has an expected AUC of `0.5`.

The application calculates the ROC curve directly in C#. It sorts the scores, groups equal values, and calculates the area between consecutive curve points using the trapezoidal rule.

```text
Area between points = (FPR₂ - FPR₁) × (TPR₁ + TPR₂) / 2
AUC = sum of these areas
```

Both numeric models use raw prediction scores for ROC calculation. Each score is paired with its actual label. Using only the final `PredictedLabel` would lose the information needed to compare different thresholds.

- The local **ROC/AUC implementation** is in [`SharedClassRocData.cs`](./src/ML.Evaluation/CurveData/SharedClassRocData.cs).

- [`SharedClassRocChart.cs`](./src/ML.Visualization/EvaluationCharts/Shared/SharedClassRocChart.cs) plots the ROC curve, selected thresholds and the random ranking baseline.

### Precision-recall curve (PR)

The [precision-recall curve](./src/ML.Evaluation/CurveData/SharedClassPrecisionRecallData.cs) plots recall on the x-axis against precision on the y-axis as the decision threshold changes. Average precision (AP) summarizes the curve by weighting each precision value by the increase in recall.

The highlighted point shows the final model decisions. Naive Bayes detected 118 of 128 spam messages and flagged 120 messages in total. This places the point at **92.19% recall** and **98.33% precision**. Flagging every message would give 100% recall, with precision equal to the spam share of `128 / 1,031 = 12.42%`.

### Cumulative gains


- **x-axis** - fraction of all messages inspected.
- **y-axis** - fraction of the target class found.
- 🔵 **Blue - ham** - messages with the lowest spam scores are inspected first.
- 🔴 **Red - spam** - messages with the highest spam scores are inspected first.
- ⚪ **Gray dashed line - random selection** - inspecting 20% of messages finds about 20% of either class on average.

The two curves inspect messages in **different orders**. Both can therefore rise above the random baseline. The application groups equal scores together so changing the order of tied messages does not change the curve.

The **highlighted point** shows how much spam was found in the highest-ranked groups that fit within 10% of the test messages. If the first group alone exceeds 10%, the application includes it in full.

For both SMS models, all 103 messages at the top of the ranking were spam.

| Metric | Calculation | Result |
| --- | --- | ---: |
| Messages inspected | 103 inspected / 1,031 test messages | 9.99% |
| Spam captured | 103 found / 128 spam messages | 80.47% |
| Spam found | Number found / total spam | 103 / 128 |
| Lift | (103 / 128) / (103 / 1,031) | 8.05× |

**Reading the chart** - A random sample of 103 messages would contain about 13 spam messages on average. Reviewing the 103 highest scores found **8.05 times** the expected number.

The highlighted point measures spam captured within a review limit (`103 / 128 = 80.47%`). FastForest flagged 110 spam messages at its selected threshold, giving **85.94% spam recall** (`110 / 128`).

Ham makes up most of the test set. Even with perfect ranking, finding all 903 ham messages requires inspecting at least **87.58%** of the 1,031 messages. Finding all 128 spam messages requires at least **12.42%**.

Every complete gains curve ends at `(100%, 100%)` because all messages have been inspected. The confusion matrix shows how many the model classified correctly.

<a id="implementation-details"></a>

## ⚙️ Implementation details

### Numeric pipeline

1. Detect the binary target column and combine the selected numeric columns into `Features`. 
2. Reserve approximately 20% of rows for testing using a stratified split with seed `42`.
3. Split the remaining records into five folds when each class has at least five records. Otherwise, use a separate validation split to assess performance during model selection.
4. Calculate replacement medians and mean-variance normalization parameters on each training partition. 
5. Train `LbfgsLogisticRegression` or `AveragedPerceptron`.
6. Select a decision threshold using validation F1. When inner folds are available, compare the tuned and reference thresholds on the outer folds. Keep the reference threshold unless tuning improves F1 across the combined outer folds.
7. For the included diabetes dataset, fit the final classifier on all 614 training records and evaluate it on the 154 test records that were excluded from training and threshold selection.

Logistic Regression applies the selected threshold to `Probability`. Averaged Perceptron applies it to the raw `Score`. Accuracy, precision, and recall are calculated from the resulting classification decisions. ROC/AUC uses the scores before applying that threshold.

**Missing measurements** - In the diabetes dataset, zeros in `Glucose`, `BloodPressure`, `SkinThickness`, `Insulin`, and `BMI` are treated as missing. Zero is a valid number of pregnancies. The preview omits 652 measurements across 376 records. All 768 records remain available for the split.

**Scaled mean** - The chart divides each class mean by the largest absolute value across both classes. For BMI, the means are 35.41 and 30.86. Dividing the unrounded means by 67.1 gives 52.77% and 45.99%. This scaling applies only to the chart.

### Text pipeline

1. Parse the label and message columns with CsvHelper, preserving quoted fields.
2. Trim values, normalize label casing, skip empty entries, reject conflicting labels, and remove duplicate messages before splitting the dataset into training and test sets.
3. Reserve approximately 20% of the messages for testing before balancing or model fitting. SMS messages that differ only in case, whitespace, or numbers stay in the same partition and validation fold.
4. Learn the mapping from labels to class IDs and extract text features using training data only.
5. For SMS, select the threshold with the highest spam F1 among those reaching at least 99% precision across the combined validation predictions. If none qualifies, use 0.5.
6. Fit the selected classifier on the full training set and evaluate it without balancing or oversampling the test messages, preserving the original class distribution within the test set.

Five-fold SMS validation requires at least five distinct training templates per class. Without five folds, the model predicts the highest-scoring class.

**FastForest**

The text features include individual words, pairs of consecutive words, and sequences of three characters. They are weighted using TF-IDF, which takes into account how often a feature appears in a message and across the training messages.

| Setting | Value |
| --- | --- |
| Number of trees per class | 120 |
| Maximum leaves per tree | 40 |
| Minimum examples per leaf | 3 |
| Feature fraction | 0.8 |
| Random seed | 42 |

ML.NET’s **OneVersusAll** trainer builds one forest per class. For SMS, the cumulative gains chart ranks messages by normalized spam probability.

**Naive Bayes**

ML.NET's default text feature extraction converts messages into numeric inputs. Examples from smaller classes are repeated to balance the training data. This is called oversampling.

With at least three independent groups per class, probability calibration uses three folds within the training set. Each fold is scored by a model trained on the other two. Temperature scaling adjusts confidence when it reduces validation log loss. The final classifier is then trained on the full training set.

Calibrated probabilities are used for log loss and threshold selection. For ranking, the model uses the difference between its spam and ham log scores. This preserves detail that can be lost when probabilities round to 0 or 1.

### Feature importance

The application shuffles one feature across the test set five times, keeping the model and threshold fixed. The change in performance indicates how much the model relies on that feature.

- **Numeric features** - F1 decrease is the original F1 minus the average F1 after shuffling. For Logistic Regression, shuffling `Glucose` lowered F1 by 15.39 pp on average. Shuffling `Age` raised F1 by 0.23 pp on average, although F1 fell in two of the five runs. This small, inconsistent change does not establish that removing age would improve the model.
- **Text features** - The application selects up to eight word or phrase features and eight character patterns based on how often they occur in each training class. It reports the average increase in log loss (Δ log loss) after shuffling.

For example, the FastForest feature `00 + space` represents two zeros followed by a space. Shuffling this pattern raised average log loss from 0.0712 to 0.0857. The probability estimates became less accurate even though spam F1 stayed at 92.44%.

### Input formats

**Numeric CSV** - Include a header, a binary target column, and numeric feature columns. Recognized target names include `Label`, `Outcome`, `Class`, `Target`, and `Y`. If none is found, the application requires exactly one column containing binary values. Use `0`/`1` or `false`/`true` labels.

**Text CSV** - Include a header, with the label in the first column and the complete message in the second. The application accepts 2 to 10 classes. Quote messages containing commas.

```csv
label,text
ham,"Hi, are we still meeting today?"
spam,"Congratulations! Claim your prize now."
```

The included dataset uses `v1` and `v2`. In 50 rows, extra fields contain text that may continue the message. The results apply only to the message text in `v2`.

The specialized cumulative gains chart, SMS template grouping, and spam precision target require exactly the `ham` and `spam` classes. For other two-class text datasets, F1 uses the second sorted label. For more than two classes, the application reports macro F1, the mean of the individual class F1 scores.

<a id="project-structure"></a>

## 🗂️ Project structure

| Project | Responsibility |
| --- | --- |
| [`ML.Data`](./src/ML.Data/ML.Data.csproj) | CSV loading, classification type and target detection, input checks, and dataset summaries |
| [`ML.DataPreparation`](./src/ML.DataPreparation/ML.DataPreparation.csproj) | Training and test splits, validation folds, SMS template grouping, class balancing, and weighting |
| [`ML.Models`](./src/ML.Models/ML.Models.csproj) | Model training, prediction, decision thresholds, confusion counts, score ranking, calibration, and feature importance |
| [`ML.Evaluation`](./src/ML.Evaluation/ML.Evaluation.csproj) | Training workflow, cross-validation, test metrics, confidence intervals, ROC/AUC, precision-recall, and cumulative gains |
| [`ML.Visualization`](./src/ML.Visualization/ML.Visualization.csproj) | Dataset and performance charts, chart selection, colors, and fonts |
| [`ML.WinForms`](./src/ML.WinForms/ML.WinForms.csproj) | Windows Forms startup project, dataset preview, training progress, cancellation, descriptions, hover cards, and PNG export |

<a id="dependencies"></a>

## 📦 Dependencies

The project uses the following framework and package versions.

| Dependency | Version |
| --- | --- |
| Target frameworks | `net8.0` and `net8.0-windows` |
| Microsoft.ML | 4.0.2 |
| Microsoft.ML.CpuMath | 4.0.2 |
| Microsoft.ML.FastTree | 4.0.2 |
| WinForms.DataVisualization | 1.9.2 |
| CsvHelper | 32.0.3 |

<a id="datasets-and-attribution"></a>

## 🗃️ Datasets and attribution

- [Pima Indians Diabetes Database on Kaggle](https://www.kaggle.com/datasets/uciml/pima-indians-diabetes-database) - numeric binary classification example.
- [SMS Spam Collection Dataset on Kaggle](https://www.kaggle.com/datasets/uciml/sms-spam-collection-dataset) - ham/spam text classification example.

Dataset licensing and attribution are governed by the respective dataset sources, separately from the application license.

<a id="license"></a>

## 📄 License

The application is distributed under the [MIT License](./LICENSE.txt).
