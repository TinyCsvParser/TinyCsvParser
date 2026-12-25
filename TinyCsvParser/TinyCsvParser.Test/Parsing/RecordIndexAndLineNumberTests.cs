using NUnit.Framework;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using TinyCsvParser.Models;

namespace TinyCsvParser.Test.Parsing;

public class NoteEntity
{
    public int Id { get; set; }
    public string Text { get; set; } = string.Empty;
}

public sealed class NoteMapping : CsvMapping<NoteEntity>
{
    public NoteMapping()
    {
        MapUsing((NoteEntity entity, ref CsvRow row) =>
        {
            if (row.Count < 2)
            {
                return MapUsingResult.Failure($"Not enough columns. Expected at least 2, but got {row.Count}.");
            }

            if (!int.TryParse(row.GetSpan(0), out int id))
            {
                return MapUsingResult.Failure($"Failed to parse ID '{row.GetString(0)}' to an integer.");
            }

            entity.Id = id;
            entity.Text = row.GetString(1);

            return MapUsingResult.Success();
        });
    }
}

[TestFixture]
public class LineAndRecordIndexTests
{
    private CsvParser<NoteEntity> CreateParser(bool skipHeader)
    {
        CsvOptions options = new(
            Delimiter: ';',
            QuoteChar: '"',
            EscapeChar: '"',
            SkipHeader: skipHeader
        );

        return new CsvParser<NoteEntity>(options, new NoteMapping());
    }

    [Test]
    public void Parser_SimpleLines_RecordAndLineNumberMatchExactly()
    {
        // Arrange
        string csvData =
            "1;First Note\n" +
            "2;Second Note\n" +
            "3;Third Note";

        CsvParser<NoteEntity> parser = CreateParser(skipHeader: false);

        // Act
        List<CsvMappingResult<NoteEntity>> results = parser.ReadFromString(csvData).ToList();

        // Assert
        Assert.That(results, Has.Count.EqualTo(3));

        Assert.Multiple(() =>
        {
            // Record Index is 0-based, line-number is 1-based
            Assert.That(results[0].RecordIndex, Is.EqualTo(0));
            Assert.That(results[0].LineNumber, Is.EqualTo(1));

            Assert.That(results[1].RecordIndex, Is.EqualTo(1));
            Assert.That(results[1].LineNumber, Is.EqualTo(2));

            Assert.That(results[2].RecordIndex, Is.EqualTo(2));
            Assert.That(results[2].LineNumber, Is.EqualTo(3));
        });
    }

    [Test]
    public void Parser_QuotedMultilineString_LineNumberJumpsCorrectly()
    {
        // Arrange
        string csvData =
            "1;\"Multi\nLine\"\n" +
            "2;Single Line";

        CsvParser<NoteEntity> parser = CreateParser(skipHeader: false);

        // Act
        List<CsvMappingResult<NoteEntity>> results = parser.ReadFromString(csvData).ToList();

        // Assert
        Assert.That(results, Has.Count.EqualTo(2));

        Assert.Multiple(() =>
        {
            Assert.That(results[0].RecordIndex, Is.EqualTo(0));
            Assert.That(results[0].LineNumber, Is.EqualTo(1));
            Assert.That(results[0].Result.Text, Is.EqualTo("Multi\nLine"));

            Assert.That(results[1].RecordIndex, Is.EqualTo(1));
            Assert.That(results[1].LineNumber, Is.EqualTo(3));
        });
    }

    [Test]
    public async Task Parser_BlankLines_AreSkippedButCountedInLineNumber()
    {
        // Arrange
        string csvData =
            "\n" +          // Line 1: Blank
            "Id;Text\n" +   // Line 2: Header
            "1;First\r\n" + // Line 3: Data
            "\r\n" +        // Line 4: Blank
            "  \t\n" +      // Line 5: Only whitespace
            "2;Second\n" +  // Line 6: Data
            "\n";           // Line 7: Blank

        CsvParser<NoteEntity> parser = CreateParser(skipHeader: true);

        // Act
        List<CsvMappingResult<NoteEntity>> results = parser.ReadFromString(csvData).ToList();
        List<CsvMappingResult<NoteEntity>> asyncResults = await parser.ReadFromStringAsync(csvData).ToListAsync();

        // Assert
        foreach (List<CsvMappingResult<NoteEntity>> records in new[] { results, asyncResults })
        {
            Assert.That(records.Select(x => (x.IsSuccess, x.RecordIndex, x.LineNumber)), Is.EqualTo(new[] { (true, 0, 3), (true, 1, 6) }));
            Assert.That(records.Select(x => x.Result.Text), Is.EqualTo(new[] { "First", "Second" }));
        }
    }

    [Test]
    public void Parser_TabSeparatedRowOfEmptyFields_IsStillARecord()
    {
        // Arrange
        CsvOptions options = new(Delimiter: '\t', QuoteChar: '"', EscapeChar: '"');

        CsvParser<Dictionary<string, object>> parser = CsvParser.CreateDictionaryParser(options, schema => { });

        // Act
        List<CsvMappingResult<Dictionary<string, object>>> results = parser.ReadFromString("A\tB\n\t\n\n1\t2\n").ToList();

        // Assert
        Assert.That(results.Select(x => x.Result["B"]), Is.EqualTo(new[] { "", "2" }));
    }

    [Test]
    public void Parser_MappingError_ProvidesCorrectRowAndLineIndices()
    {
        // Arrange
        string csvData =
            "1;Valid\n" +
            "invalid_id;Error here\n" +
            "3;Valid again";

        CsvParser<NoteEntity> parser = CreateParser(skipHeader: false);

        // Act
        List<CsvMappingResult<NoteEntity>> results = parser.ReadFromString(csvData).ToList();

        // Assert
        Assert.That(results, Has.Count.EqualTo(3));

        Assert.That(results[0].IsSuccess, Is.True);
        Assert.That(results[2].IsSuccess, Is.True);

        CsvMappingResult<NoteEntity> errorResult = results[1];

        Assert.That(errorResult.IsSuccess, Is.False);

        Assert.Multiple(() =>
        {
            Assert.That(errorResult.RecordIndex, Is.EqualTo(1));
            Assert.That(errorResult.LineNumber, Is.EqualTo(2));

            CsvMappingError error = errorResult.Error;

            Assert.That(error.RecordIndex, Is.EqualTo(1));
            Assert.That(error.LineNumber, Is.EqualTo(2));
            // Assert auf die spezifische Fehlermeldung aus dem MapUsingResult
            Assert.That(error.Value, Contains.Substring("Failed to parse ID 'invalid_id'"));
        });
    }

    [Test]
    public void Parser_WithSkipHeader_StartsRecordIndexAtZeroButLineNumberAtTwo()
    {
        // Arrange
        string csvData =
            "Id;Text\n" +
            "1;First Note\n" +
            "2;Second Note";

        CsvParser<NoteEntity> parser = CreateParser(skipHeader: true);

        // Act
        List<CsvMappingResult<NoteEntity>> results = parser.ReadFromString(csvData).ToList();

        // Assert
        Assert.That(results, Has.Count.EqualTo(2));

        Assert.Multiple(() =>
        {
            Assert.That(results[0].RecordIndex, Is.EqualTo(0));
            Assert.That(results[0].LineNumber, Is.EqualTo(2));

            Assert.That(results[1].RecordIndex, Is.EqualTo(1));
            Assert.That(results[1].LineNumber, Is.EqualTo(3));
        });
    }

    [Test]
    public async Task ReadFromStringAsync_WithCrLineEndings_ReportsPhysicalLineNumbers()
    {
        string csvData =
            "1;First Note\r" +
            "2;Second Note\r" +
            "3;Third Note\r";

        CsvParser<NoteEntity> parser = CreateParser(skipHeader: false);

        List<CsvMappingResult<NoteEntity>> syncResults = parser.ReadFromString(csvData).ToList();
        List<CsvMappingResult<NoteEntity>> asyncResults = new();

        await foreach (CsvMappingResult<NoteEntity> result in parser.ReadFromStringAsync(csvData))
        {
            asyncResults.Add(result);
        }

        Assert.That(asyncResults, Has.Count.EqualTo(3));
        Assert.That(asyncResults.Select(x => x.LineNumber), Is.EqualTo(syncResults.Select(x => x.LineNumber)));
        Assert.That(asyncResults.Select(x => x.LineNumber), Is.EqualTo(new[] { 1, 2, 3 }));
    }

    [Test]
    public async Task ReadFromStringAsync_WithCrInsideQuotedField_AdvancesLineNumber()
    {
        string csvData =
            "1;\"Multi\rLine\"\n" +
            "2;Single Line";

        CsvParser<NoteEntity> parser = CreateParser(skipHeader: false);

        List<CsvMappingResult<NoteEntity>> syncResults = parser.ReadFromString(csvData).ToList();
        List<CsvMappingResult<NoteEntity>> asyncResults = new();

        await foreach (CsvMappingResult<NoteEntity> result in parser.ReadFromStringAsync(csvData))
        {
            asyncResults.Add(result);
        }

        Assert.That(asyncResults, Has.Count.EqualTo(2));
        Assert.That(asyncResults.Select(x => x.LineNumber), Is.EqualTo(syncResults.Select(x => x.LineNumber)));
        Assert.That(asyncResults.Select(x => x.LineNumber), Is.EqualTo(new[] { 1, 3 }));
    }

    [Test]
    public async Task ReadAsync_WithQuotedCrLfSplitAcrossReads_CountsOneLineBreak()
    {
        string csvData =
            "1;\"Multi\r\nLine\"\r\n" +
            "2;Single Line";

        CsvParser<NoteEntity> parser = CreateParser(skipHeader: false);
        byte[] bytes = Encoding.UTF8.GetBytes(csvData);
        using SingleByteReadStream stream = new(bytes);

        List<CsvMappingResult<NoteEntity>> asyncResults = new();

        await foreach (CsvMappingResult<NoteEntity> result in parser.ReadAsync(stream))
        {
            asyncResults.Add(result);
        }

        Assert.That(asyncResults, Has.Count.EqualTo(2));
        Assert.That(asyncResults[0].LineNumber, Is.EqualTo(1));
        Assert.That(asyncResults[1].LineNumber, Is.EqualTo(3));
    }

    private sealed class SingleByteReadStream : Stream
    {
        private readonly byte[] _data;
        private int _position;

        public SingleByteReadStream(byte[] data) => _data = data;

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => _data.Length;
        public override long Position { get => _position; set => _position = (int)value; }

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (_position >= _data.Length || count == 0)
            {
                return 0;
            }

            buffer[offset] = _data[_position++];
            return 1;
        }

        public override ValueTask<int> ReadAsync(System.Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (_position >= _data.Length || buffer.IsEmpty)
            {
                return ValueTask.FromResult(0);
            }

            buffer.Span[0] = _data[_position++];
            return ValueTask.FromResult(1);
        }

        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new System.NotSupportedException();
        public override void SetLength(long value) => throw new System.NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new System.NotSupportedException();
    }
}