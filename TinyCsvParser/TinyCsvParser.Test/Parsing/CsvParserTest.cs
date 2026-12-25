// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using TinyCsvParser.Models;

namespace TinyCsvParser.Test.Parsing;

[TestFixture]
public class CsvParserTest
{
    private class Person
    {
        public string FirstName { get; set; }
        public string LastName { get; set; }
        public DateTime BirthDate { get; set; }
    }

    private class CsvPersonMapping : CsvMapping<Person>
    {
        public CsvPersonMapping()
        {
            MapProperty(0, x => x.FirstName);
            MapProperty(1, x => x.LastName);
            MapProperty(2, x => x.BirthDate);
        }
    }

    private class CsvNameMapping : CsvMapping<Person>
    {
        public CsvNameMapping()
        {
            MapProperty(0, x => x.FirstName);
            MapProperty(1, x => x.LastName);
        }
    }

    [Test]
    public void ToStringTest()
    {
        CsvOptions csvParserOptions = CsvOptions.Default;
        CsvPersonMapping csvMapper = new();
        CsvParser<Person> csvParser = new(csvParserOptions, csvMapper);

        var result = string.Empty;
        Assert.DoesNotThrow(() => result = csvParser.ToString());
        Assert.IsNotEmpty(result);
    }

    [Test]
    public void SkipHeaderTest()
    {
        CsvOptions csvOptions = CsvOptions.Default with
        {
            SkipHeader = true
        };

        CsvPersonMapping csvMapper = new();
        CsvParser<Person> csvParser = new(csvOptions, csvMapper);

        StringBuilder stringBuilder = new StringBuilder()
            .AppendLine("FirstName;LastName;BirthDate")
            .AppendLine("Philipp;Wagner;1986/05/12")
            .AppendLine("Max;Mustermann;2014/01/01");

        List<CsvMappingResult<Person>> result = csvParser
            .ReadFromString(stringBuilder.ToString())
            .ToList();

        Assert.AreEqual(2, result.Count);

        Assert.IsTrue(result.All(x => x.IsSuccess));

        Assert.AreEqual("Philipp", result[0].Result.FirstName);
        Assert.AreEqual("Wagner", result[0].Result.LastName);

        Assert.AreEqual(1986, result[0].Result.BirthDate.Year);
        Assert.AreEqual(5, result[0].Result.BirthDate.Month);
        Assert.AreEqual(12, result[0].Result.BirthDate.Day);

        Assert.AreEqual("Max", result[1].Result.FirstName);
        Assert.AreEqual("Mustermann", result[1].Result.LastName);

        Assert.AreEqual(2014, result[1].Result.BirthDate.Year);
        Assert.AreEqual(1, result[1].Result.BirthDate.Month);
        Assert.AreEqual(1, result[1].Result.BirthDate.Day);
    }

    [Test]
    public void DoNotSkipHeaderTest()
    {
        CsvOptions csvOptions = CsvOptions.Default with
        {
            SkipHeader = false
        };

        CsvPersonMapping csvMapper = new();
        CsvParser<Person> csvParser = new(csvOptions, csvMapper);

        StringBuilder stringBuilder = new StringBuilder()
            .AppendLine("Philipp;Wagner;1986/05/12")
            .AppendLine("Max;Mustermann;2014/01/01");

        List<CsvMappingResult<Person>> result = csvParser
            .ReadFromString(stringBuilder.ToString())
            .ToList();

        Assert.AreEqual(2, result.Count);

        Assert.IsTrue(result.All(x => x.IsSuccess));

        Assert.AreEqual("Philipp", result[0].Result.FirstName);
        Assert.AreEqual("Wagner", result[0].Result.LastName);

        Assert.AreEqual(1986, result[0].Result.BirthDate.Year);
        Assert.AreEqual(5, result[0].Result.BirthDate.Month);
        Assert.AreEqual(12, result[0].Result.BirthDate.Day);

        Assert.AreEqual("Max", result[1].Result.FirstName);
        Assert.AreEqual("Mustermann", result[1].Result.LastName);

        Assert.AreEqual(2014, result[1].Result.BirthDate.Year);
        Assert.AreEqual(1, result[1].Result.BirthDate.Month);
        Assert.AreEqual(1, result[1].Result.BirthDate.Day);
    }

    private class CsvPersonHeaderMapping : CsvMapping<Person>
    {
        public CsvPersonHeaderMapping()
        {
            MapProperty("FirstName", x => x.FirstName);
            MapProperty("LastName", x => x.LastName);
            MapProperty("BirthDate", x => x.BirthDate);
        }
    }


    [Test]
    public void UseColumnNamesTest()
    {
        CsvOptions csvOptions = CsvOptions.Default with
        {
            SkipHeader = false
        };

        CsvPersonHeaderMapping csvMapper = new();
        CsvParser<Person> csvParser = new(csvOptions, csvMapper);

        StringBuilder stringBuilder = new StringBuilder()
            .AppendLine("FirstName;LastName;BirthDate")
            .AppendLine("Philipp;Wagner;1986/05/12")
            .AppendLine("Max;Mustermann;2014/01/01");

        List<CsvMappingResult<Person>> result = csvParser
            .ReadFromString(stringBuilder.ToString())
            .ToList();

        Assert.AreEqual(2, result.Count);

        Assert.IsTrue(result.All(x => x.IsSuccess));

        Assert.AreEqual("Philipp", result[0].Result.FirstName);
        Assert.AreEqual("Wagner", result[0].Result.LastName);

        Assert.AreEqual(1986, result[0].Result.BirthDate.Year);
        Assert.AreEqual(5, result[0].Result.BirthDate.Month);
        Assert.AreEqual(12, result[0].Result.BirthDate.Day);

        Assert.AreEqual("Max", result[1].Result.FirstName);
        Assert.AreEqual("Mustermann", result[1].Result.LastName);

        Assert.AreEqual(2014, result[1].Result.BirthDate.Year);
        Assert.AreEqual(1, result[1].Result.BirthDate.Month);
        Assert.AreEqual(1, result[1].Result.BirthDate.Day);
    }

    [Test]
    public void EmptyDataTest()
    {
        CsvOptions csvOptions = CsvOptions.Default with
        {
            SkipHeader = true
        };

        CsvPersonMapping csvMapper = new();
        CsvParser<Person> csvParser = new(csvOptions, csvMapper);

        StringBuilder stringBuilder = new StringBuilder()
            .AppendLine("FirstName;LastName;BirthDate");

        List<CsvMappingResult<Person>> result = csvParser
            .ReadFromString(stringBuilder.ToString())
            .ToList();

        Assert.AreEqual(0, result.Count);
    }

    [Test]
    public void UseValidQuotesTest()
    {
        CsvOptions csvOptions = CsvOptions.Default with
        {
            SkipHeader = false
        };

        CsvPersonHeaderMapping csvMapper = new();
        CsvParser<Person> csvParser = new(csvOptions, csvMapper);

        StringBuilder stringBuilder = new StringBuilder()
            .AppendLine("FirstName;LastName;BirthDate")
            .AppendLine("\"Max\";Mustermann;2014/01/01");

        List<CsvMappingResult<Person>> result = csvParser
            .ReadFromString(stringBuilder.ToString())
            .ToList();

        Assert.AreEqual(1, result.Count);

        Assert.IsTrue(result.All(x => x.IsSuccess));

        Assert.AreEqual("Max", result[0].Result.FirstName);
        Assert.AreEqual("Mustermann", result[0].Result.LastName);

        Assert.AreEqual(2014, result[0].Result.BirthDate.Year);
        Assert.AreEqual(1, result[0].Result.BirthDate.Month);
        Assert.AreEqual(1, result[0].Result.BirthDate.Day);
    }

    [Test]
    public void UseInvalidQuotesTest()
    {
        CsvOptions csvOptions = CsvOptions.Default with
        {
            SkipHeader = false
        };

        CsvPersonHeaderMapping csvMapper = new();
        CsvParser<Person> csvParser = new(csvOptions, csvMapper);

        StringBuilder stringBuilder = new StringBuilder()
            .AppendLine("FirstName;LastName;BirthDate")
            .AppendLine("Philipp \"Phil\" Eric; Wagner;1986/05/12")
            .AppendLine("Max;Mustermann;2014/01/01");

        List<CsvMappingResult<Person>> result = csvParser
            .ReadFromString(stringBuilder.ToString())
            .ToList();

        Assert.AreEqual(2, result.Count);

        Assert.IsTrue(result[0].IsError);

        CsvMappingError error = result[0].Error;

        Assert.AreEqual(0, error.RecordIndex);
        Assert.AreEqual(2, error.LineNumber);
        Assert.AreEqual(0, error.ColumnIndex);
        Assert.That(error.Value, Does.Contain("Unexpected quote character"));

        Assert.IsTrue(result[1].IsSuccess);
        Assert.AreEqual(1, result[1].RecordIndex);
        Assert.AreEqual("Max", result[1].Result.FirstName);
    }

    [Test]
    public void UseTextAfterClosingQuoteTest()
    {
        CsvOptions csvOptions = CsvOptions.Default with
        {
            SkipHeader = false
        };

        CsvPersonHeaderMapping csvMapper = new();
        CsvParser<Person> csvParser = new(csvOptions, csvMapper);

        StringBuilder stringBuilder = new StringBuilder()
            .AppendLine("FirstName;LastName;BirthDate")
            .AppendLine("\"Philipp\" Eric;Wagner;1986/05/12");

        List<CsvMappingResult<Person>> result = csvParser
            .ReadFromString(stringBuilder.ToString())
            .ToList();

        Assert.AreEqual(1, result.Count);

        Assert.IsTrue(result[0].IsError);

        CsvMappingError error = result[0].Error;

        Assert.AreEqual(0, error.RecordIndex);
        Assert.AreEqual(2, error.LineNumber);
        Assert.AreEqual(0, error.ColumnIndex);
        Assert.That(error.Value, Does.Contain("after closing quote"));
    }

    [Test]
    public async Task ReadFromStringAsync_ShouldReadTheSameRecordsAsReadFromString()
    {
        CsvOptions csvOptions = CsvOptions.Default with
        {
            SkipHeader = true
        };

        CsvNameMapping csvMapper = new();
        CsvParser<Person> csvParser = new(csvOptions, csvMapper);

        StringBuilder stringBuilder = new StringBuilder()
            .AppendLine("FirstName;LastName")
            .AppendLine("Philipp;Wagner")
            .AppendLine("Max;Mustermann");

        string csv = stringBuilder.ToString();

        List<string> expected = csvParser
            .ReadFromString(csv)
            .Select(x => x.Result.LastName)
            .ToList();

        List<string> actual = new();

        await foreach (CsvMappingResult<Person> result in csvParser.ReadFromStringAsync(csv))
        {
            actual.Add(result.Result.LastName);
        }

        Assert.AreEqual(2, actual.Count);
        Assert.AreEqual(expected, actual);
        Assert.AreEqual("Wagner", actual[0]);
        Assert.AreEqual("Mustermann", actual[1]);
    }

    [Test]
    public async Task ReadFromStringAsync_ShouldReadAQuotedFieldContainingALineBreak()
    {
        CsvOptions csvOptions = CsvOptions.Default with
        {
            SkipHeader = true
        };

        CsvNameMapping csvMapper = new();
        CsvParser<Person> csvParser = new(csvOptions, csvMapper);

        StringBuilder stringBuilder = new StringBuilder()
            .AppendLine("FirstName;LastName")
            .AppendLine("Philipp;\"Wag")
            .AppendLine("ner\"");

        List<CsvMappingResult<Person>> result = new();

        await foreach (CsvMappingResult<Person> mappingResult in csvParser.ReadFromStringAsync(stringBuilder.ToString()))
        {
            result.Add(mappingResult);
        }

        Assert.AreEqual(1, result.Count);
        Assert.IsTrue(result[0].IsSuccess);
        Assert.AreEqual("Wag" + Environment.NewLine + "ner", result[0].Result.LastName);
    }

    [TestCase('"', "\"The \"\"Great\"\" Gatsby\"", "The \"Great\" Gatsby")]
    [TestCase('\\', "\"The \\\"Great\\\" Gatsby\"", "The \"Great\" Gatsby")]
    [TestCase('\\', "\"6\\\" nail\"", "6\" nail")]
    [TestCase('\\', "\"C:\\\\ 6\\\" nail\"", "C:\\ 6\" nail")]
    [TestCase('\\', "\"C:\\\\\"", "C:\\\\")]
    public async Task MapProperty_ShouldUnescapeAQuotedField(char escapeChar, string field, string expected)
    {
        CsvOptions csvOptions = CsvOptions.Default with
        {
            EscapeChar = escapeChar,
            SkipHeader = false
        };

        CsvParser<Person> csvParser = new(csvOptions, new CsvNameMapping());

        string csv = $"Philipp;{field}\nMax;Mustermann\n";

        List<string> sync = csvParser
            .ReadFromString(csv)
            .Select(x => x.Result.LastName)
            .ToList();

        List<string> async = new();

        await foreach (CsvMappingResult<Person> result in csvParser.ReadFromStringAsync(csv))
        {
            async.Add(result.Result.LastName);
        }

        Assert.AreEqual(new[] { expected, "Mustermann" }, sync);
        Assert.AreEqual(new[] { expected, "Mustermann" }, async);
    }

    [Test]
    public async Task ReadFromStringAsync_ShouldReadAFileLargerThanOneBuffer()
    {
        // Some of the umlauts and line breaks fall on a buffer boundary
        string csv = string.Concat(Enumerable.Range(0, 5000).Select(i => $"Zoë {i};Müller\r\n"));

        await AssertReadFromStringAsyncReturnsTheSameResults(csv);
    }

    [Test]
    public async Task ReadFromStringAsync_ShouldSkipAByteOrderMark()
    {
        await AssertReadFromStringAsyncReturnsTheSameResults("\uFEFFPhilipp;Wagner\n");
    }

    [Test]
    public async Task ReadFromStringAsync_ShouldReportAnUnclosedQuote()
    {
        await AssertReadFromStringAsyncReturnsTheSameResults("Philipp;Wagner\nMax;\"Mustermann");
    }

    [TestCase("utf-16")]
    [TestCase("utf-16BE")]
    [TestCase("utf-32")]
    [TestCase("shift_jis")]
    [TestCase("iso-8859-1")]
    public async Task ReadAsync_ShouldReadOtherEncodings(string encodingName)
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        Encoding encoding = Encoding.GetEncoding(encodingName);

        // The second byte of "\u8868" is a backslash in Shift-JIS, which is also the default escape character
        string name = encoding.IsSingleByte ? "M\u00FCller" : "\u8868";
        string csv = $"\"{name}\";\"Wag\nner\"\nMax;{name}\n";

        CsvParser<Person> csvParser = new(CsvOptions.Default with { Encoding = encoding }, new CsvNameMapping());

        using MemoryStream stream = new([.. encoding.GetPreamble(), .. encoding.GetBytes(csv)]);

        List<string> actual = new();

        await foreach (CsvMappingResult<Person> result in csvParser.ReadAsync(stream))
        {
            actual.Add(result.IsSuccess ? result.Result.FirstName + ";" + result.Result.LastName : result.Error.ToString());
        }

        Assert.AreEqual(new[] { $"{name};Wag\nner", $"Max;{name}" }, actual);
    }

    [TestCase("\r\n")]
    [TestCase("\n")]
    [TestCase("\r")]
    public async Task ReadFromString_ShouldKeepTheLineBreaksInAQuotedField(string lineBreak)
    {
        string csv = $"Philipp;\"Wag{lineBreak}{lineBreak}ner\"{lineBreak}Max;Mustermann{lineBreak}";

        List<CsvMappingResult<Person>> result = new CsvParser<Person>(CsvOptions.Default, new CsvNameMapping())
            .ReadFromString(csv)
            .ToList();

        Assert.AreEqual(new[] { $"Wag{lineBreak}{lineBreak}ner", "Mustermann" }, result.Select(x => x.Result.LastName));
        Assert.AreEqual(new[] { 1, 4 }, result.Select(x => x.LineNumber));

        await AssertReadFromStringAsyncReturnsTheSameResults(csv);
    }

    [Test]
    public async Task ReadFromString_ShouldKeepALineBreakSplitAcrossBuffers()
    {
        // The records have different lengths, so the parts of a line break fall on both sides of a buffer boundary
        string csv = string.Concat(Enumerable.Range(0, 20000).Select(i => $"{i};\"Muster\r\nmann\"\r\n"));

        List<CsvMappingResult<Person>> result = new CsvParser<Person>(CsvOptions.Default with { SkipHeader = false }, new CsvNameMapping())
            .ReadFromString(csv)
            .ToList();

        Assert.AreEqual(20000, result.Count);
        Assert.IsTrue(result.All(x => x.Result.LastName == "Muster\r\nmann"));
        Assert.AreEqual(39999, result[^1].LineNumber);

        await AssertReadFromStringAsyncReturnsTheSameResults(csv);
    }

    [TestCase("5\" pipe;Steel")]
    [TestCase("Pipe;5\"")]
    [TestCase("Pipe;5\";\"two\nlines\"")]
    [TestCase("\"Philipp\" \"Eric;Wagner")]
    public async Task ReadFromString_ShouldContinueWithTheNextRecordAfterAMisplacedQuote(string malformed)
    {
        string csv = $"{malformed}\nMax;Mustermann\nPhilipp;\"Wag\nner\"\n";

        List<CsvMappingResult<Person>> result = new CsvParser<Person>(CsvOptions.Default with { SkipHeader = false }, new CsvNameMapping())
            .ReadFromString(csv)
            .ToList();

        Assert.AreEqual(3, result.Count);
        Assert.IsTrue(result[0].IsError);
        Assert.AreEqual("Mustermann", result[1].Result.LastName);
        Assert.AreEqual("Wag\nner", result[2].Result.LastName);

        await AssertReadFromStringAsyncReturnsTheSameResults(csv);
    }

    [TestCase(';')]
    [TestCase('\u00A7')]
    [TestCase('\u2502')]
    public async Task ReadFromStringAsync_ShouldReadALineBreakInAnyQuotedField(char delimiter)
    {
        CsvParser<Person> csvParser = new(CsvOptions.Default with { Delimiter = delimiter, SkipHeader = false }, new CsvNameMapping());

        List<string> actual = new();

        await foreach (CsvMappingResult<Person> result in csvParser.ReadFromStringAsync($"\"Phi\nlipp\"{delimiter}\"Wag\nner\"\nMax{delimiter}Mustermann\n"))
        {
            actual.Add(result.Result.FirstName + " " + result.Result.LastName);
        }

        Assert.AreEqual(new[] { "Phi\nlipp Wag\nner", "Max Mustermann" }, actual);
    }

    private static async Task AssertReadFromStringAsyncReturnsTheSameResults(string csv)
    {
        CsvOptions csvOptions = CsvOptions.Default with
        {
            SkipHeader = false
        };

        CsvParser<Person> csvParser = new(csvOptions, new CsvNameMapping());

        List<string> expected = csvParser
            .ReadFromString(csv)
            .Select(x => x.IsSuccess ? x.Result.FirstName + ";" + x.Result.LastName : x.Error.ToString())
            .ToList();

        List<string> actual = new();

        await foreach (CsvMappingResult<Person> result in csvParser.ReadFromStringAsync(csv))
        {
            actual.Add(result.IsSuccess ? result.Result.FirstName + ";" + result.Result.LastName : result.Error.ToString());
        }

        Assert.AreEqual(expected, actual);
    }
}