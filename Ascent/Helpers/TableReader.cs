using HtmlAgilityPack;

namespace Ascent.Helpers;

public interface ITableReader
{
    int RowCount { get; }
    int ColCount { get; }

    bool HasNext();
    bool Next();
    string Get(int colIndex);
    string Get(string colName);
    string[] GetAll();
    int EmptyCellCount();
    bool HasColumn(string colName);
    bool HasColumns(string[] colNames);
}

public sealed class CsvReader : ITableReader
{
    private readonly List<string[]> _rows = [];
    private readonly Dictionary<string, int> _colIndexes = new();
    private int _currentRowIndex;

    public int RowCount => _rows.Count;
    public int ColCount => _rows[0].Length;

    public CsvReader(Stream input)
    {
        using var csv = CsvHelper.CsvReader.Create(input, new()
        {
            Separator = ',',
            TrimWhitespace = true,
            MalformedData = CsvHelper.CsvMalformedDataHandling.Throw,
            FieldCountMismatch = CsvHelper.CsvFieldCountHandling.Throw
        });

        var header = csv.Headers.Select(name => name.Trim()).ToArray();
        if (header.Length == 0 || header.All(string.IsNullOrEmpty))
            throw new InvalidDataException("The CSV file needs a header row.");

        for (int i = 0; i < header.Length; ++i)
            if (header[i] != "" && !_colIndexes.TryAdd(header[i], i))
                throw new InvalidDataException($"Duplicate CSV column '{header[i]}'.");

        // Check the entire file before importers start saving individual records.
        _rows.Add(header);
        while (csv.Read())
        {
            var row = new string[ColCount];
            for (int i = 0; i < ColCount; ++i)
                row[i] = csv.GetString(i).Trim();

            if (!row.All(string.IsNullOrEmpty))
                _rows.Add(row);
        }
    }

    public bool HasNext() => _currentRowIndex + 1 < RowCount;

    public bool Next()
    {
        if (!HasNext()) return false;
        ++_currentRowIndex;
        return true;
    }

    public string Get(int colIndex) => _rows[_currentRowIndex][colIndex];

    public string Get(string colName) => Get(_colIndexes[colName]);

    public string[] GetAll() => _rows[_currentRowIndex];

    public int EmptyCellCount() => GetAll().Count(string.IsNullOrEmpty);

    public bool HasColumn(string colName) => _colIndexes.ContainsKey(colName);

    public bool HasColumns(string[] colNames) => colNames.All(HasColumn);
}

public class HtmlTableReader : ITableReader
{
    private readonly HtmlDocument _doc;
    private readonly HtmlNodeCollection _rows;
    private readonly Dictionary<string, int> _colIndexes = new Dictionary<string, int>();

    private int _currentRowIndex = 0;
    private string[] _currentRow;
    private int _currentEmptyCellCount;

    public int RowCount => _rows.Count;
    public int ColCount => _colIndexes.Count;

    public HtmlTableReader(Stream input)
    {
        _doc = new HtmlDocument();
        _doc.Load(input);
        _rows = _doc.DocumentNode.SelectNodes("//tr");

        var headerCells = _rows[0].SelectNodes("th|td");
        for (int i = 0; i < headerCells.Count; ++i)
            _colIndexes.Add(headerCells[i].InnerText, i);

        _currentRow = new string[ColCount];
    }

    public bool HasNext() => _currentRowIndex + 1 < RowCount;

    public bool Next()
    {
        if (++_currentRowIndex >= RowCount)
            return false;

        int i = 0;
        _currentEmptyCellCount = 0;
        foreach (var cell in _rows[_currentRowIndex].SelectNodes("th|td"))
        {
            _currentRow[i++] = cell.InnerText.Trim();
            if (cell.InnerText.Trim() == "")
                ++_currentEmptyCellCount;
        }

        return true;
    }

    public string Get(int colIndex) => _currentRow[colIndex];

    public string Get(string colName) => _currentRow[_colIndexes[colName]];

    public string[] GetAll() => _currentRow;

    public int EmptyCellCount() => _currentEmptyCellCount;

    public bool HasColumn(string colName) => _colIndexes.ContainsKey(colName);

    public bool HasColumns(string[] colNames)
    {
        foreach (var colName in colNames)
            if (!HasColumn(colName)) return false;
        return true;
    }
}
