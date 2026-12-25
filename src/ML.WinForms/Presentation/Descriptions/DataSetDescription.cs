using ML.Data;
using ML.WinForms.Operations;

namespace ML.WinForms.Presentation
{
    /// <summary>
    /// formats the preview label and the original CSV checks for the dataset menu
    /// </summary>
    internal static class DataSetDescription
    {
        internal static (string Full, string Compact) Summary(LoadedDataSet dataSet)
        {
            string task = dataSet.Kind == DataSetKind.Binary ? "Binary" : "Text";
            string rows = $"{dataSet.Table.Rows.Count:N0} rows";
            string label = $"{task} classification ({rows})";
            if (dataSet.BinaryInputs is { Identifiers.Count: > 0 } inputs)
            {
                string status = inputs.IncludeIdentifiers ? "included" : "excluded";
                label = $"{task} | {rows} | ID {status}";
            }

            string compact = $"{task} | {rows}";
            int excluded = dataSet.Checks.TargetCopies.Count;
            if (excluded > 0)
            {
                compact = excluded == 1 ? "1 target copy excluded" : $"{excluded:N0} target copies excluded";
                label = $"{task} | {rows} | {compact}";
            }
            return (label, compact);
        }

        internal static string Details(LoadedDataSet dataSet)
        {
            var checks = dataSet.Checks;
            var lines = new List<string>();
            string split = $"{dataSet.TrainingData.GetRowCount():N0} training | {dataSet.TestData.GetRowCount():N0} test";

            if (dataSet.BinaryInputs is { } inputs)
            {
                int count = inputs.Features.Count;
                lines.Add($"{count:N0} {(count == 1 ? "feature" : "features")} | {split}");
                lines.Add($"The positive class is defined by {dataSet.LabelColumn} = 1 or True.");
                if (inputs.Identifiers.Count > 0)
                {
                    var names = inputs.Identifiers.Select(i => dataSet.Table.Columns[i].ColumnName);
                    string choice = inputs.IncludeIdentifiers ? "Included" : "Excluded";
                    lines.Add($"{choice} identifiers | {ColumnNames(names)}");
                }
                if (checks.UnverifiedIdentifiers.Count > 0)
                    lines.Add($"Possible IDs kept as features | {ColumnNames(checks.UnverifiedIdentifiers)}");
                if (checks.ConstantColumns.Count > 0)
                    lines.Add($"Constant features | {ColumnNames(checks.ConstantColumns)}");
                if (checks.TargetCopies.Count > 0)
                    lines.Add($"Excluded copies of the target or its inverse | {ColumnNames(checks.TargetCopies)}");
                if (checks.Duplicates > 0)
                    lines.Add($"Repeated records kept | {checks.Duplicates:N0}");
                if (checks.ExtraDiabetesColumns)
                    lines.Add("Extra columns prevent recognition of the diabetes dataset. The program treats zeros as recorded values.");
                if (checks.UnexpectedValues > 0)
                    lines.Add($"Negative measurements or zero age | {checks.UnexpectedValues:N0}");
                if (checks.MissingMeasurements > 0)
                {
                    string unit = checks.MissingMeasurements == 1 ? "measurement" : "measurements";
                    string rows = checks.MissingRows == 1 ? "row" : "rows";
                    lines.Add($"{checks.MissingMeasurements:N0} missing {unit} in {checks.MissingRows:N0} {rows}.");
                    lines.Add("The model replaces missing values with the median for that feature in the training set.");
                }
            }
            else
            {
                lines.Add(split);
                lines.Add($"The labels in {dataSet.LabelColumn} identify the message categories.");
                if (checks.MissingRows > 0)
                    lines.Add($"Rows skipped because the label or message is blank | {checks.MissingRows:N0}");
                if (checks.Duplicates > 0)
                    lines.Add(checks.Duplicates == 1
                        ? "One duplicate message removed before splitting."
                        : $"{checks.Duplicates:N0} duplicate messages removed before splitting.");
                if (checks.ExtraFields > 0)
                    lines.Add(checks.ExtraFields == 1
                        ? "One row contains extra fields after the message. Training ignores these fields."
                        : $"{checks.ExtraFields:N0} rows contain extra fields after the message. Training ignores these fields.");
            }

            return string.Join(Environment.NewLine, lines);
        }

        private static string ColumnNames(IEnumerable<string> names)
        {
            var list = names.ToArray();
            string sample = string.Join(", ", list.Take(3));
            return list.Length > 3 ? $"{sample} and {list.Length - 3} more" : sample;
        }
    }
}
