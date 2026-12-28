using CsvHelper;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Ascent.Helpers;

public static class CsvFile
{
    public static bool TryRead(IFormFile file, ModelStateDictionary modelState, out CsvReader reader,
        params string[] requiredColumns)
    {
        reader = null;
        if (file == null || file.Length == 0 || !file.FileName.EndsWith(".csv", StringComparison.OrdinalIgnoreCase))
        {
            modelState.AddModelError("", "Choose a nonempty CSV file.");
            return false;
        }

        try
        {
            var csv = new CsvReader(file.OpenReadStream());
            var missing = requiredColumns.Where(name => !csv.HasColumn(name)).ToArray();
            if (missing.Length > 0)
            {
                modelState.AddModelError("", $"The CSV file is missing {string.Join(", ", missing)}.");
                return false;
            }

            reader = csv;
            return true;
        }
        catch (CsvFormatException ex)
        {
            modelState.AddModelError("", $"Check the quotes and column count in CSV record {ex.RecordNumber}.");
            return false;
        }
        catch (InvalidDataException ex)
        {
            modelState.AddModelError("", ex.Message);
            return false;
        }
    }

    public static FileContentResult Download(string fileName, Action<CsvWriter> write)
    {
        using var stream = new MemoryStream();
        // Treat formula-like user input as text when the CSV is opened in a spreadsheet.
        using (var csv = CsvWriter.Create(stream, new() { Injection = CsvInjection.Escape }))
            write(csv);

        return new FileContentResult(stream.ToArray(), "text/csv; charset=utf-8") { FileDownloadName = fileName };
    }
}
