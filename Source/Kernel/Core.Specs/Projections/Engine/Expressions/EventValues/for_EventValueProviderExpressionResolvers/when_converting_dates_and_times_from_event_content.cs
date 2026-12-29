// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Globalization;
using Cratis.Chronicle.Schemas;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Projections.Engine.Expressions.EventValues.for_EventValueProviderExpressionResolvers;

public class when_converting_dates_and_times_from_event_content : given.an_appended_event
{
    EventValueProviderExpressionResolvers _resolvers;

    void Establish() => _resolvers = new(new TypeFormats(), NullLogger<EventValueProviderExpressionResolvers>.Instance);

    [Theory]
    [InlineData(DateTimeKind.Utc)]
    [InlineData(DateTimeKind.Unspecified)]
    [InlineData(DateTimeKind.Local)]
    void should_keep_the_date_time_and_precision_for_each_kind(DateTimeKind kind)
    {
        var timestamp = new DateTime(2026, 12, 29, 23, 4, 5, 123, kind).AddTicks(4567);
        var expected = kind == DateTimeKind.Local ? timestamp.ToUniversalTime() : DateTime.SpecifyKind(timestamp, DateTimeKind.Utc);

        Project(timestamp, "date").ShouldEqual(DateOnly.FromDateTime(expected));
        Project(timestamp, "time").ShouldEqual(TimeOnly.FromDateTime(expected));
        Project(timestamp, "date-time-offset").ShouldEqual(new DateTimeOffset(expected));
    }

    [Fact]
    void should_project_a_date_as_utc_midnight()
    {
        var result = (DateTime)Project(new DateOnly(2026, 12, 29), "date-time");
        result.ShouldEqual(new DateTime(2026, 12, 29, 0, 0, 0, DateTimeKind.Utc));
        result.Kind.ShouldEqual(DateTimeKind.Utc);
    }

    [Theory]
    [InlineData("date")]
    [InlineData("time")]
    [InlineData("date-time")]
    void should_read_offset_text_like_an_offset_timestamp(string format)
    {
        var timestamp = new DateTimeOffset(2026, 12, 29, 23, 4, 0, TimeSpan.FromHours(-7));
        object expected = format switch
        {
            "date" => new DateOnly(2026, 12, 30),
            "time" => new TimeOnly(6, 4),
            _ => new DateTime(2026, 12, 30, 6, 4, 0, DateTimeKind.Utc)
        };
        Project("2026-12-29T23:04:00-07:00", format).ShouldEqual(expected);
        Project(timestamp, format).ShouldEqual(expected);
    }

    [Theory]
    [InlineData("2026-12-29", "date")]
    [InlineData("23:04:05.1234567", "time")]
    [InlineData("2026-12-29T23:04:00Z", "date")]
    [InlineData("2026-12-29T23:04:00Z", "time")]
    [InlineData("2026-12-29T23:04:00", "date")]
    [InlineData("2026-12-29T23:04:00", "time")]
    [InlineData("2026-12-29T23:04:00-07:00", "date-time-offset")]
    [InlineData("01:02:03", "duration")]
    void should_read_iso_text(string input, string format)
    {
        object expected = format switch
        {
            "date" => new DateOnly(2026, 12, 29),
            "time" when input.Contains('T') => new TimeOnly(23, 4),
            "time" => new TimeOnly(23, 4, 5).Add(TimeSpan.FromTicks(1_234_567)),
            "date-time-offset" => new DateTimeOffset(2026, 12, 29, 23, 4, 0, TimeSpan.FromHours(-7)),
            _ => new TimeSpan(1, 2, 3)
        };
        Project(input, format).ShouldEqual(expected);
    }

    object Project(object value, string format)
    {
        var originalCulture = CultureInfo.CurrentCulture;
        try
        {
            var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
            culture.DateTimeFormat.ShortDatePattern = "dd.MM.yyyy";
            culture.DateTimeFormat.DateSeparator = ".";
            culture.NumberFormat.NumberDecimalSeparator = ",";
            CultureInfo.CurrentCulture = culture;
            var property = new JsonSchemaProperty { Type = JsonObjectType.String, Format = format };
            var content = new ExpandoObject();
            ((IDictionary<string, object?>)content)["SomethingElse"] = value;
            return _resolvers.Resolve(property, "SomethingElse")(@event with { Content = content });
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
        }
    }
}
