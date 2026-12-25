using NUnit.Framework;
using System.Collections.Generic;
using System.Dynamic;
using System.Linq;
using System.Threading.Tasks;
using TinyCsvParser.Models;
using TinyCsvParser.TypeConverters;

namespace TinyCsvParser.Test.Parsing;

[TestFixture]
public class CsvParserFactoryTests
{
    private const string CsvData = "Id;Price\n1;42.5\n2;99.9";
    private CsvOptions _options;

    [SetUp]
    public void Setup()
    {
        _options = new CsvOptions(';', '"', '"', SkipHeader: false);
    }

    [Test]
    public void CreateDictionary_WithSchemaInstance_ParsesCorrectly()
    {
        // Arrange
        CsvSchema schema = new();
        schema.Add<int>("Id");
        schema.Add<double>("Price");

        // Act
        CsvParser<Dictionary<string, object>> parser = CsvParser.CreateDictionaryParser(_options, schema);
        List<CsvMappingResult<Dictionary<string, object>>> results = parser.ReadFromString(CsvData).ToList();

        // Assert
        Assert.That(results, Has.Count.EqualTo(2));
        Assert.That(results[0].IsSuccess, Is.True);

        Dictionary<string, object> firstRow = results[0].Result;
        Assert.That(firstRow["Id"], Is.EqualTo(1));
        Assert.That(firstRow["Price"], Is.EqualTo(42.5d));
    }

    [Test]
    public void CreateDictionary_WithDelegate_ParsesCorrectly()
    {
        // Act
        CsvParser<Dictionary<string, object>> parser = CsvParser.CreateDictionaryParser(_options, schema =>
        {
            schema.Add<int>("Id");
            schema.Add<double>("Price");
        });

        List<CsvMappingResult<Dictionary<string, object>>> results = parser.ReadFromString(CsvData).ToList();

        // Assert
        Assert.That(results, Has.Count.EqualTo(2));
        Assert.That(results[1].IsSuccess, Is.True);

        Dictionary<string, object> secondRow = results[1].Result;
        Assert.That(secondRow["Id"], Is.EqualTo(2));
        Assert.That(secondRow["Price"], Is.EqualTo(99.9d));
    }

    [Test]
    public void CreateDictionary_WithExplicitConverter_ParsesCorrectly()
    {
        // Arrange
        CsvSchema schema = new();
        schema.Add("Id", new Int32Converter());
        schema.Add("Price", new DoubleConverter());

        // Act
        CsvParser<Dictionary<string, object>> parser = CsvParser.CreateDictionaryParser(_options, schema);
        List<CsvMappingResult<Dictionary<string, object>>> results = parser.ReadFromString(CsvData).ToList();

        // Assert
        Assert.That(results, Has.Count.EqualTo(2));
        Assert.That(results[0].IsSuccess, Is.True);

        Dictionary<string, object> firstRow = results[0].Result;
        Assert.That(firstRow["Id"], Is.EqualTo(1));
        Assert.That(firstRow["Price"], Is.EqualTo(42.5d));
    }

    [Test]
    public void CreateExpando_WithSchemaInstance_ParsesCorrectly()
    {
        // Arrange
        CsvSchema schema = new();
        schema.Add<int>("Id");
        schema.Add<double>("Price");

        // Act
        CsvParser<ExpandoObject> parser = CsvParser.CreateExpandoParser(_options, schema);
        List<CsvMappingResult<ExpandoObject>> results = parser.ReadFromString(CsvData).ToList();

        // Assert
        Assert.That(results, Has.Count.EqualTo(2));
        Assert.That(results[0].IsSuccess, Is.True);

        dynamic firstRow = results[0].Result;
        Assert.That(firstRow.Id, Is.EqualTo(1));
        Assert.That(firstRow.Price, Is.EqualTo(42.5d));
    }

    [Test]
    public void CreateExpando_WithDelegate_ParsesCorrectly()
    {
        // Act
        CsvParser<ExpandoObject> parser = CsvParser.CreateExpandoParser(_options, schema =>
        {
            schema.Add<int>("Id");
            schema.Add<double>("Price");
        });

        List<CsvMappingResult<ExpandoObject>> results = parser.ReadFromString(CsvData).ToList();

        // Assert
        Assert.That(results, Has.Count.EqualTo(2));
        Assert.That(results[1].IsSuccess, Is.True);

        dynamic secondRow = results[1].Result;
        Assert.That(secondRow.Id, Is.EqualTo(2));
        Assert.That(secondRow.Price, Is.EqualTo(99.9d));
    }

    [Test]
    public void Factory_ParsesUnmappedColumnsAsString()
    {
        // Arrange
        string csvWithExtraCol = "Id;Name\n1;John Doe";

        CsvParser<Dictionary<string, object>> parser = CsvParser.CreateDictionaryParser(_options, schema =>
        {
            schema.Add<int>("Id");
        });

        // Act
        List<CsvMappingResult<Dictionary<string, object>>> results = parser.ReadFromString(csvWithExtraCol).ToList();

        // Assert
        Assert.That(results[0].IsSuccess, Is.True);
        Dictionary<string, object> row = results[0].Result;

        Assert.That(row["Id"], Is.TypeOf<int>());
        Assert.That(row["Id"], Is.EqualTo(1));

        Assert.That(row["Name"], Is.TypeOf<string>());
        Assert.That(row["Name"], Is.EqualTo("John Doe"));
    }

    [Test]
    public async Task DictionaryParser_ReadsTheHeaderOfEveryFile()
    {
        // Arrange
        CsvParser<Dictionary<string, object>> parser = CsvParser.CreateDictionaryParser(_options, schema => schema.Add<int>("Id"));

        // Act
        Dictionary<string, object> first = parser.ReadFromString("Id;Name\n1;Ann").Single().Result;
        Dictionary<string, object> second = parser.ReadFromString("Name;Id\nBob;2").Single().Result;
        List<CsvMappingResult<Dictionary<string, object>>> third = [];

        await foreach (CsvMappingResult<Dictionary<string, object>> result in parser.ReadFromStringAsync("Id;City\n3;Rome"))
        {
            third.Add(result);
        }

        // Assert
        Assert.That(first, Is.EqualTo(new Dictionary<string, object> { ["Id"] = 1, ["Name"] = "Ann" }));
        Assert.That(second, Is.EqualTo(new Dictionary<string, object> { ["Name"] = "Bob", ["Id"] = 2 }));
        Assert.That(third.Single().Result, Is.EqualTo(new Dictionary<string, object> { ["Id"] = 3, ["City"] = "Rome" }));
    }

    [Test]
    public void ExpandoParser_ReadsTheHeaderOfEveryFile()
    {
        // Arrange
        CsvParser<ExpandoObject> parser = CsvParser.CreateExpandoParser(_options, schema => schema.Add<int>("Id"));

        // Act
        dynamic first = parser.ReadFromString("Id;Name\n1;Ann").Single().Result;
        dynamic second = parser.ReadFromString("Name;Id\nBob;2").Single().Result;

        // Assert
        Assert.That(first.Id, Is.EqualTo(1));
        Assert.That(first.Name, Is.EqualTo("Ann"));
        Assert.That(second.Id, Is.EqualTo(2));
        Assert.That(second.Name, Is.EqualTo("Bob"));
    }
}