// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using NUnit.Framework;
using System.Collections.Generic;
using System.Linq;
using TinyCsvParser.Core;
using TinyCsvParser.Models;

namespace TinyCsvParser.Test.Parsing;

public class Rfc4180Row
{
    public List<string> Fields { get; } = new();
}

public class Rfc4180Mapping : ICsvMapping<Rfc4180Row>
{
    public CsvMappingResult<Rfc4180Row> Map(ref CsvRow row, CsvHeaderResolution? headerResolution = null)
    {
        var entity = new Rfc4180Row();
        for (int i = 0; i < row.Count; i++)
        {
            entity.Fields.Add(row.GetString(i));
        }

        return new CsvMappingResult<Rfc4180Row>(entity, row.RecordIndex, row.LineNumber);
    }
}

[TestFixture]
public class CsvOptionsRfc4180Test
{
    private static List<string> Parse(string input)
    {
        var parser = new CsvParser<Rfc4180Row>(CsvOptions.Rfc4180, new Rfc4180Mapping());
        var result = parser.ReadFromString(input).Single();

        Assert.That(result.IsSuccess, Is.True, "The record should parse without a mapping error.");

        return result.Result.Fields;
    }

    [Test]
    public void Rfc4180_ShouldSplitFieldsOnComma()
    {
        // RFC 4180 section 2: fields are separated by commas.
        Assert.That(Parse("a,b,c"), Is.EqualTo(new[] { "a", "b", "c" }));
    }

    [Test]
    public void Rfc4180_ShouldUnescapeDoubledQuotes()
    {
        // RFC 4180 section 2: a quote inside a quoted field is escaped by doubling it.
        Assert.That(Parse("\"a\"\"b\",c"), Is.EqualTo(new[] { "a\"b", "c" }));
    }

    [Test]
    public void Rfc4180_ShouldKeepDelimiterInsideQuotedField()
    {
        Assert.That(Parse("\"a,b\",c"), Is.EqualTo(new[] { "a,b", "c" }));
    }

    [Test]
    public void Default_ShouldKeepSemicolonDelimiter()
    {
        // The library default is unchanged by the preset: it still splits on semicolons.
        var parser = new CsvParser<Rfc4180Row>(CsvOptions.Default, new Rfc4180Mapping());
        var result = parser.ReadFromString("a;b").Single();

        Assert.That(result.IsSuccess, Is.True);
        Assert.That(result.Result.Fields, Is.EqualTo(new[] { "a", "b" }));
    }
}
