// Codex - GPT-6

using System.Data;
using CsvHelper;
using UICatalog.Scenarios;

namespace UICatalogTests.Scenarios;

public class CsvEditorTests
{
    [Fact]
    public void ReadCsv_UsesTheHeaderAndKeepsTheFirstRecord ()
    {
        string file = Path.GetTempFileName ();

        try
        {
            File.WriteAllText (file, "Name,Note\r\nAlice,\"one, two\"\r\nBob,\r\n");
            using DataTable table = CsvEditor.ReadCsv (file, out int records);

            Assert.Equal ("Name", table.Columns [0].ColumnName);
            Assert.Equal ("Note", table.Columns [1].ColumnName);
            Assert.Equal (2, records);
            Assert.Equal ("Alice", table.Rows [0][0]);
            Assert.Equal ("one, two", table.Rows [0][1]);
            Assert.Equal ("Bob", table.Rows [1][0]);
            Assert.Equal (string.Empty, table.Rows [1][1]);
        }
        finally
        {
            File.Delete (file);
        }
    }

    [Theory]
    [InlineData ("Alice,\"unfinished\r\nBob,next", typeof (CsvFormatException))]
    [InlineData ("Alice", typeof (IndexOutOfRangeException))]
    public void ReadCsv_RejectsMalformedOrIncompleteRecords (string record, Type exceptionType)
    {
        string file = Path.GetTempFileName ();

        try
        {
            File.WriteAllText (file, $"Name,Note\r\n{record}\r\n");

            Assert.Throws (exceptionType, () => CsvEditor.ReadCsv (file, out _));
        }
        finally
        {
            File.Delete (file);
        }
    }

    [Theory]
    [InlineData ("")]
    [InlineData ("\r\n")]
    public void ReadCsv_RejectsFilesWithoutAHeader (string contents)
    {
        string file = Path.GetTempFileName ();

        try
        {
            File.WriteAllText (file, contents);

            Assert.Throws<InvalidDataException> (() => CsvEditor.ReadCsv (file, out _));
        }
        finally
        {
            File.Delete (file);
        }
    }

    [Fact]
    public void ReadCsv_KeepsAHeaderOnlyFileAsASingleCommaDelimitedColumn ()
    {
        string file = Path.GetTempFileName ();

        try
        {
            File.WriteAllText (file, "Name;Title\r\n");
            using DataTable table = CsvEditor.ReadCsv (file, out _);

            DataColumn column = Assert.Single (table.Columns.Cast<DataColumn> ());
            Assert.Equal ("Name;Title", column.ColumnName);
            Assert.Empty (table.Rows);
        }
        finally
        {
            File.Delete (file);
        }
    }

    [Fact]
    public void WriteCsv_ReplacesTheFileAndRoundTripsEditedCells ()
    {
        string file = Path.GetTempFileName ();

        try
        {
            File.WriteAllText (file, "Name,Note\r\nAlice,original\r\nBob," + new string ('x', 100));
            using DataTable table = CsvEditor.ReadCsv (file, out _);
            table.Rows.RemoveAt (1);
            table.Columns [1].ColumnName = "Note, edited";
            table.Rows [0][1] = "你好, \"Alice\"\r\nNext line";
            table.Columns.Add ("Amount", typeof (double));
            table.Rows [0][2] = 12.5;

            CsvEditor.WriteCsv (file, table);

            using DataTable saved = CsvEditor.ReadCsv (file, out _);
            Assert.Single (saved.Rows.Cast<DataRow> ());
            Assert.Equal ("Note, edited", saved.Columns [1].ColumnName);
            Assert.Equal ("Alice", saved.Rows [0][0]);
            Assert.Equal (table.Rows [0][1], saved.Rows [0][1]);
            Assert.Equal ("12.5", saved.Rows [0][2]);
        }
        finally
        {
            File.Delete (file);
        }
    }
}
