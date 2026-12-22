// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using NUnit.Framework;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using TinyCsvParser.Models;
using TinyCsvParser.TypeConverters;

namespace TinyCsvParser.Test.Parsing;

[TestFixture]
public class EnumConverterTest
{
    private enum VehicleTypeEnum
    {
        Car,
        Bike
    }

    private class Vehicle
    {
        public VehicleTypeEnum VehicleType { get; set; }

        public string Name { get; set; }
    }

    private class CsvVehicleMapping : CsvMapping<Vehicle>
    {
        public CsvVehicleMapping()
        {
            MapProperty(0, x => x.VehicleType, new EnumConverter<VehicleTypeEnum>());
            MapProperty(1, x => x.Name);
        }
    }

    [Test]
    public void CustomEnumConverterTest()
    {
        CsvOptions csvParserOptions = CsvOptions.Default with { SkipHeader = true };
        CsvVehicleMapping csvMapper = new();
        CsvParser<Vehicle> csvParser = new(csvParserOptions, csvMapper);

        StringBuilder stringBuilder = new StringBuilder()
            .AppendLine("VehicleType;Name")
            .AppendLine("Car;Suzuki Swift")
            .AppendLine("Bike;A Bike");

        List<CsvMappingResult<Vehicle>> result = csvParser
            .ReadFromString(stringBuilder.ToString())
            .ToList();

        Assert.AreEqual(VehicleTypeEnum.Car, result[0].Result.VehicleType);
        Assert.AreEqual("Suzuki Swift", result[0].Result.Name);

        Assert.AreEqual(VehicleTypeEnum.Bike, result[1].Result.VehicleType);
        Assert.AreEqual("A Bike", result[1].Result.Name);
    }

    private enum SByteEnum : sbyte { Neg = -128, Pos = 127 }
    private enum ByteEnum : byte { Zero = 0, Max = 255 }
    private enum ShortEnum : short { Neg = -5, Max = short.MaxValue }
    private enum UShortEnum : ushort { Zero = 0, Max = ushort.MaxValue }
    private enum IntEnum : int { One = 1 }
    private enum UIntEnum : uint { Big = 3_000_000_000U }
    private enum LongEnum : long { Big = 5_000_000_000L, Neg = -5_000_000_000L }
    private enum ULongEnum : ulong { Huge = 10_000_000_000UL }

    [Test]
    public void EnumConverter_ShouldConvertNumericValuesAcrossUnderlyingTypes()
    {
        AssertNumeric(new EnumConverter<SByteEnum>(), "127", SByteEnum.Pos);
        AssertNumeric(new EnumConverter<SByteEnum>(), "-128", SByteEnum.Neg);
        Assert.IsFalse(new EnumConverter<SByteEnum>().TryConvert("200", out _));
        Assert.IsFalse(new EnumConverter<SByteEnum>().TryConvert("-129", out _));

        AssertNumeric(new EnumConverter<ByteEnum>(), "255", ByteEnum.Max);
        Assert.IsFalse(new EnumConverter<ByteEnum>().TryConvert("256", out _));
        Assert.IsFalse(new EnumConverter<ByteEnum>().TryConvert("-1", out _));

        AssertNumeric(new EnumConverter<ShortEnum>(), "-5", ShortEnum.Neg);
        Assert.IsFalse(new EnumConverter<ShortEnum>().TryConvert("40000", out _));
        Assert.IsFalse(new EnumConverter<ShortEnum>().TryConvert("-40000", out _));

        AssertNumeric(new EnumConverter<UShortEnum>(), "65535", UShortEnum.Max);
        Assert.IsFalse(new EnumConverter<UShortEnum>().TryConvert("65536", out _));
        Assert.IsFalse(new EnumConverter<UShortEnum>().TryConvert("-1", out _));

        AssertNumeric(new EnumConverter<IntEnum>(), "1", IntEnum.One);
        Assert.IsFalse(new EnumConverter<IntEnum>().TryConvert("9999999999", out _));

        AssertNumeric(new EnumConverter<UIntEnum>(), "3000000000", UIntEnum.Big);
        Assert.IsFalse(new EnumConverter<UIntEnum>().TryConvert("-1", out _));

        AssertNumeric(new EnumConverter<LongEnum>(), "5000000000", LongEnum.Big);
        AssertNumeric(new EnumConverter<LongEnum>(), "-5000000000", LongEnum.Neg);

        AssertNumeric(new EnumConverter<ULongEnum>(), "10000000000", ULongEnum.Huge);
        Assert.IsFalse(new EnumConverter<ULongEnum>().TryConvert("-1", out _));

        var customLong = new EnumConverter<LongEnum>(new Dictionary<string, LongEnum> { ["big"] = LongEnum.Big });
        AssertNumeric(customLong, "5000000000", LongEnum.Big);

        Assert.IsTrue(new NullableEnumConverter<LongEnum>().TryConvert("5000000000", out LongEnum? nullableLong));
        Assert.AreEqual(LongEnum.Big, nullableLong);
        Assert.IsFalse(new NullableEnumConverter<ByteEnum>().TryConvert("256", out _));
    }

    private static void AssertNumeric<TEnum>(EnumConverter<TEnum> converter, string input, TEnum expected) where TEnum : struct, System.Enum
    {
        Assert.IsTrue(converter.TryConvert(input, out TEnum actual), $"Expected '{input}' to parse as {typeof(TEnum).Name}");
        Assert.AreEqual(expected, actual);
    }
}