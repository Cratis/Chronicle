// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using Cratis.Arc.EntityFrameworkCore;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.ReadModels;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_KeyColumnValues;

public class when_turning_a_key_into_text_and_back : Specification
{
    static readonly DateTime _moment = new DateTime(2024, 3, 1, 13, 14, 15).AddTicks(1234567);

    static readonly object[] _keys =
    [
        new TimeOnly(23, 59, 30).Add(TimeSpan.FromTicks(1234567)),
        new DateOnly(2024, 3, 1),
        DateTime.SpecifyKind(_moment, DateTimeKind.Utc),
        DateTime.SpecifyKind(_moment, DateTimeKind.Local),
        _moment,
        new DateTimeOffset(_moment, TimeSpan.FromHours(2)),
        42,
        5000000000UL,
        0.1d + 0.2d,
        1.50m,
        true,
        Guid.Parse("0f8fad5b-d9cb-469f-a165-70867728950e")
    ];

    static readonly (object Key, string StoredText)[] _textKeys =
    [
        (0.1d, "0.1"),
        (0.1f, "0.1"),
        (0.1m, "0.1"),
        (0, "0"),
        (42, "42"),
        (-5, "-5"),
        (new DateTime(2024, 10, 27, 0, 30, 0).AddTicks(1234567), "10/27/2024 00:30:00"),
        (true, "True"),
        (DayOfWeek.Monday, "Monday"),
        ("0,1_42", "0,1_42"),
        (new DateTimeOffset(_moment, TimeSpan.FromHours(2)), "2024-03-01T13:14:15.1234567+02:00"),
        (new DateOnly(2024, 3, 1), "2024-03-01"),
        (new TimeOnly(23, 59, 30).Add(TimeSpan.FromTicks(1234567)), "23:59:30.1234567"),
        (TimeSpan.FromTicks(1234567), "00:00:00.1234567"),
        (Guid.Parse("0f8fad5b-d9cb-469f-a165-70867728950e"), "0f8fad5b-d9cb-469f-a165-70867728950e"),
        (new Amount(0.1m), "0.1")
    ];

    public static TheoryData<int> Keys => [.. Enumerable.Range(0, _keys.Length)];

    public static TheoryData<int> TextKeys => [.. Enumerable.Range(0, _textKeys.Length)];

    [Theory]
    [MemberData(nameof(Keys))]
    public void should_give_back_the_same_value_under_any_culture(int index)
    {
        var key = _keys[index];
        var column = new ProjectedColumn("id", key.GetType(), true, false, false, false);
        var original = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("nb-NO");
        try
        {
            var result = KeyColumnValues.For(column, KeyColumnValues.ToText(column, key), DatabaseType.Sqlite);

            result.ShouldEqual(key);
            if (key is DateTime dateTime) ((DateTime)result!).Kind.ShouldEqual(dateTime.Kind);
            if (key is DateTimeOffset offset) ((DateTimeOffset)result!).Offset.ShouldEqual(offset.Offset);
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    [Theory]
    [MemberData(nameof(TextKeys))]
    public void should_use_the_same_text_for_storage_and_lookup(int index)
    {
        var (key, storedText) = _textKeys[index];
        var column = new ProjectedColumn("id", typeof(string), true, false, false, false);
        var original = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("nb-NO");
        try
        {
            var written = KeyColumnValues.For(column, key, DatabaseType.Sqlite);
            var searched = KeyColumnValues.ToText(column, key);

            (written, searched).ShouldEqual(((object?)storedText, storedText));
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    record Amount(decimal Value) : ConceptAs<decimal>(Value);
}
