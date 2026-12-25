using System.Data;
using System.Globalization;
using System.Text;
using CsvHelper;
using CsvHelper.Configuration;

namespace ML.Data
{
    /// <summary>
    /// loads CSV records into a DataTable for preview and training
    /// </summary>
    public class CsvDataTableReader
    {
        /// <summary>
        /// reads the CSV header and checks for cancellation between records
        /// </summary>
        public DataTable LoadData(string filePath, CancellationToken token = default)
        {
            token.ThrowIfCancellationRequested();
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
                throw new ArgumentException("The CSV file could not be found. Check the file name and location.", nameof(filePath));

            var configuration = new CsvConfiguration(CultureInfo.InvariantCulture)
            {
                Delimiter = ",",
                HasHeaderRecord = true,
                IgnoreBlankLines = true,
                ShouldSkipRecord = _ =>
                {
                    token.ThrowIfCancellationRequested();
                    return false;
                },
                DetectColumnCountChanges = true,
                TrimOptions = TrimOptions.Trim,
                PrepareHeaderForMatch = header => header.Header?.Trim()
            };

            DataTable table;
            try
            {
                table = ReadTable(filePath, new UTF8Encoding(false, true), configuration);
            }
            catch (DecoderFallbackException)
            {
                // retry with Latin-1 for SMS files containing invalid UTF-8 bytes
                table = ReadTable(filePath, Encoding.Latin1, configuration);
            }

            if (table.Rows.Count == 0 || table.Columns.Count == 0)
                throw new InvalidDataException("The CSV file needs a header and at least one data row.");

            return table;
        }

        private static DataTable ReadTable(string filePath, Encoding encoding, CsvConfiguration configuration)
        {
            using var reader = new StreamReader(filePath, encoding);
            using var csv = new CsvReader(reader, configuration);
            try
            {
                using var records = new CsvDataReader(csv);

                // reject duplicate names before DataTable renames them
                // allow the unnamed trailing columns in the SMS dataset
                var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (string header in csv.HeaderRecord ?? [])
                {
                    if (!string.IsNullOrWhiteSpace(header) && !names.Add(header.Trim()))
                        throw new InvalidDataException(
                            $"Duplicate column name '{header}'. Give each column a unique name.");
                }

                var table = new DataTable();
                table.Load(records);
                return table;
            }
            catch (CsvHelperException error)
            {
                throw new InvalidDataException(
                    $"Check the CSV at record {csv.Parser.Row}. Use the same number of fields as the header " +
                    "and quote any text that contains a comma.", error);
            }
        }
    }
}
