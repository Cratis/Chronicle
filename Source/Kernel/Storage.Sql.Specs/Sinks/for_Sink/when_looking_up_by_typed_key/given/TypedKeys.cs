// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_typed_key.given;

/// <summary>
/// The key types a SQL read model can have, with two distinct keys of each.
/// </summary>
public static class TypedKeys
{
    public static TheoryData<string> All =>
    [
        "time", "time-fraction", "date-time-utc", "date-time-unspecified", "date-time-offset", "date",
        "int32", "int64", "uint64", "double", "decimal", "boolean", "guid"
    ];

    /// <summary>
    /// Gets keys of another type than their column, whose own text differs from the text of the stored value.
    /// </summary>
    public static TheoryData<string> OfAnotherTypeThanTheColumn => ["float-in-double", "double-in-decimal"];

    public static TypedKey For(string name) => name switch
    {
        "time" => new(Text("time"), new TimeOnly(23, 59, 0), new TimeOnly(23, 59, 30)),
        "time-fraction" => new(Text("time"), new TimeOnly(23, 59, 30).Add(TimeSpan.FromTicks(1234567)), new TimeOnly(23, 59, 30)),
        "date-time-utc" => new(Text("date-time"), Moment(DateTimeKind.Utc), Moment(DateTimeKind.Utc).AddMinutes(1)),
        "date-time-unspecified" => new(Text("date-time"), Moment(DateTimeKind.Unspecified), Moment(DateTimeKind.Unspecified).AddMinutes(1)),
        "date-time-offset" => new(Text("date-time-offset"), new DateTimeOffset(Moment(DateTimeKind.Unspecified), TimeSpan.Zero), new DateTimeOffset(Moment(DateTimeKind.Unspecified), TimeSpan.FromHours(2))),
        "date" => new(Text("date"), new DateOnly(2024, 3, 1), new DateOnly(2024, 3, 2)),
        "int32" => new(Number("integer", "int32"), 42, 43),
        "int64" => new(Number("integer", "int64"), 5000000000L, 5000000001L),
        "uint64" => new(Number("integer", "uint64"), 5000000000UL, 5000000001UL),
        "double" => new(Number("number", "double"), 1d, 1.5d),
        "decimal" => new(Number("number", "decimal"), 2m, 1.5m),
        "float-in-double" => new(Number("number", "double"), 0.1f, 1.1f),
        "double-in-decimal" => new(Number("number", "decimal"), 0.1d + 0.2d, 1.1d),
        "boolean" => new("""{"type":"boolean"}""", true, false),
        "guid" => new(Text("guid"), Guid.Parse("0f8fad5b-d9cb-469f-a165-70867728950e"), Guid.Parse("7c9e6679-7425-40de-944b-e07fc1f90ae7")),
        _ => throw new ArgumentOutOfRangeException(nameof(name), name, "Unknown key type")
    };

    /// <summary>
    /// The lossless text of a key, as an event source would give it.
    /// </summary>
    /// <param name="value">The typed key.</param>
    /// <returns>The invariant text.</returns>
    public static string TextOf(object value) => value switch
    {
        TimeOnly time => time.ToString("O", CultureInfo.InvariantCulture),
        DateOnly date => date.ToString("O", CultureInfo.InvariantCulture),
        DateTime dateTime => dateTime.ToString("O", CultureInfo.InvariantCulture),
        DateTimeOffset dateTimeOffset => dateTimeOffset.ToString("O", CultureInfo.InvariantCulture),
        IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString()!
    };

    static DateTime Moment(DateTimeKind kind) => new DateTime(2024, 3, 1, 13, 14, 15, kind).AddTicks(1234560);

    static string Text(string format) => $$"""{"type":"string","format":"{{format}}"}""";

    static string Number(string type, string format) => $$"""{"type":"{{type}}","format":"{{format}}"}""";
}
