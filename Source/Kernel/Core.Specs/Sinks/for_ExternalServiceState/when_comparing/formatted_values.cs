// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;

namespace Cratis.Chronicle.Sinks.for_ExternalServiceState.when_comparing;

public class formatted_values : Specification
{
    [Theory]
    [InlineData("date-time", "1990-01-02T03:04:05Z")]
    [InlineData("date-time-offset", "1990-01-02T03:04:05+05:30")]
    [InlineData("guid", "abcdefab-1234-4567-8901-abcdefabcdef")]
    public void should_compare_typed_values_to_their_text(string format, string text)
    {
        var value = format switch
        {
            "date-time" => JsonValue.Create(new DateTime(1990, 1, 2, 3, 4, 5, DateTimeKind.Utc)),
            "date-time-offset" => JsonValue.Create(new DateTimeOffset(1990, 1, 2, 3, 4, 5, TimeSpan.FromMinutes(330))),
            "guid" => JsonValue.Create(Guid.Parse("abcdefab-1234-4567-8901-abcdefabcdef")),
            _ => throw new ArgumentOutOfRangeException(nameof(format))
        };
        var typed = new JsonObject { ["value"] = value };
        var textual = JsonNode.Parse($$$"""{"value":"{{{text}}}"}""")!.AsObject();

        (ExternalServiceState.AreEquivalent(typed, textual), ExternalServiceState.AreEquivalent(textual, typed))
            .ShouldEqual((true, true));
    }

    [Theory]
    [InlineData("03:04:05", "03:04:05.000", true)]
    [InlineData("03:04:05.1200000", "03:04:05.12", true)]
    [InlineData("10:00:00", "10:00", true)]
    [InlineData("03:04:05", "3:04:05 AM", false)]
    public void should_only_normalize_clock_texts_with_the_same_value(string left, string right, bool expected) =>
        ExternalServiceState.AreEquivalent(new() { ["value"] = left }, new() { ["value"] = right }).ShouldEqual(expected);
}
