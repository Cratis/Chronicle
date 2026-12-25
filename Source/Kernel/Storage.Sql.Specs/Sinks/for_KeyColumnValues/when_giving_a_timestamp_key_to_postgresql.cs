// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.EntityFrameworkCore;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.ReadModels;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_KeyColumnValues;

public class when_giving_a_timestamp_key_to_postgresql : Specification
{
    static readonly ProjectedColumn _dateTime = new("id", typeof(DateTime), true, false, false, false);
    static readonly ProjectedColumn _dateTimeOffset = new("id", typeof(DateTimeOffset), true, false, false, false);

    [Theory]
    [InlineData(DateTimeKind.Utc)]
    [InlineData(DateTimeKind.Unspecified)]
    public void should_keep_the_clock_time_as_utc(DateTimeKind kind)
    {
        var result = (DateTime)KeyColumnValues.For(_dateTime, new DateTime(2024, 3, 1, 13, 0, 0, kind), DatabaseType.PostgreSql)!;

        result.ShouldEqual(new DateTime(2024, 3, 1, 13, 0, 0, DateTimeKind.Utc));
        result.Kind.ShouldEqual(DateTimeKind.Utc);
    }

    [Fact]
    public void should_give_an_offset_timestamp_in_universal_time()
    {
        var key = new DateTimeOffset(2024, 3, 1, 13, 0, 0, TimeSpan.FromHours(2));

        var result = (DateTimeOffset)KeyColumnValues.For(_dateTimeOffset, key, DatabaseType.PostgreSql)!;

        result.Offset.ShouldEqual(TimeSpan.Zero);
        result.ShouldEqual(key);
    }
}
