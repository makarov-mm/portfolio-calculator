namespace Portfolio.Infrastructure;

/// <summary>One data row of a semicolon-separated file, with its origin for error messages.</summary>
internal readonly record struct CsvRow(string FileName, int LineNumber, string[] Columns)
{
    public string this[int column] => Columns[column];

    public InvalidDataException Error(string message) => new($"{FileName} line {LineNumber}: {message}");
}

internal static class CsvFile
{
    private const char Separator = ';';

    /// <summary>Reads the rows after the header; blank lines are skipped, every row must have <paramref name="columns"/> fields.</summary>
    public static IEnumerable<CsvRow> Read(string path, int columns)
    {
        string fileName = Path.GetFileName(path);
        int lineNumber = 0;

        foreach (string line in File.ReadLines(path))
        {
            lineNumber++;
            if (lineNumber == 1 || string.IsNullOrWhiteSpace(line))
                continue; // header

            string[] fields = line.Split(Separator, StringSplitOptions.TrimEntries);
            var row = new CsvRow(fileName, lineNumber, fields);
            if (fields.Length != columns)
                throw row.Error($"expected {columns} columns, got {fields.Length}.");

            yield return row;
        }
    }
}
