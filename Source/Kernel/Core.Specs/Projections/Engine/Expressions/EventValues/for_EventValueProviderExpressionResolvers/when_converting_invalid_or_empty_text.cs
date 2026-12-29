// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Text.Json.Nodes;
using Cratis.Chronicle.given;
using Cratis.Chronicle.Schemas;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Projections.Engine.Expressions.EventValues.for_EventValueProviderExpressionResolvers;

public class when_converting_invalid_or_empty_text : given.an_appended_event
{
    [Theory]
    [InlineData("not-a-date", JsonObjectType.String, "date", "DateOnly")]
    [InlineData("not-a-time", JsonObjectType.String, "time", "TimeOnly")]
    [InlineData("not-a-timestamp", JsonObjectType.String, "date-time-offset", "DateTimeOffset")]
    [InlineData("not-a-duration", JsonObjectType.String, "duration", "TimeSpan")]
    [InlineData("99999999999", JsonObjectType.Integer, null, "Int32")]
    [InlineData("99999999999", JsonObjectType.String, "int32", "Int32")]
    void should_clear_unreadable_text_and_log_only_the_property_and_types(string text, JsonObjectType type, string? format, string expectedType)
    {
        var logger = new CapturingLogger<EventValueProviderExpressionResolvers>();

        Project(text, type, format, logger).ShouldBeNull();

        AssertWarning(logger, expectedType, nameof(String)).ShouldNotContain(text);
    }

    [Theory]
    [InlineData(42L, JsonObjectType.String, "date", "DateOnly")]
    [InlineData(42L, JsonObjectType.String, "date-time-offset", "DateTimeOffset")]
    [InlineData(42L, JsonObjectType.String, "guid", "Guid")]
    [InlineData(99999999999L, JsonObjectType.Integer, null, "Int32")]
    void should_clear_unconvertible_numbers_and_warn(long number, JsonObjectType type, string? format, string expectedType)
    {
        var logger = new CapturingLogger<EventValueProviderExpressionResolvers>();

        Project(number, type, format, logger).ShouldBeNull();

        AssertWarning(logger, expectedType, nameof(Int64)).ShouldNotContain(number.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    [Fact]
    void should_clear_an_object_that_is_not_a_wrapped_scalar()
    {
        var logger = new CapturingLogger<EventValueProviderExpressionResolvers>();
        var value = new ExpandoObject();
        ((IDictionary<string, object?>)value)["tenant"] = "redacted";

        Project(value, JsonObjectType.String, "guid", logger).ShouldBeNull();

        AssertWarning(logger, nameof(Guid), nameof(ExpandoObject)).ShouldNotContain("redacted");
    }

    [Theory]
    [InlineData(JsonObjectType.String, "date")]
    [InlineData(JsonObjectType.String, "time")]
    [InlineData(JsonObjectType.String, "date-time")]
    [InlineData(JsonObjectType.String, "date-time-offset")]
    [InlineData(JsonObjectType.String, "duration")]
    [InlineData(JsonObjectType.String, "guid")]
    [InlineData(JsonObjectType.Integer, null)]
    [InlineData(JsonObjectType.Number, null)]
    [InlineData(JsonObjectType.Boolean, null)]
    void should_project_empty_text_as_null_and_warn_for_non_text_targets(JsonObjectType type, string? format)
    {
        var logger = new CapturingLogger<EventValueProviderExpressionResolvers>();

        Project(string.Empty, type, format, logger).ShouldBeNull();

        logger.Entries.Single().Level.ShouldEqual(LogLevel.Warning);
    }

    [Theory]
    [InlineData("""{"type":"string","format":"date","compliance":[{"metadataType":"PII","details":""}]}""", "encrypted")]
    [InlineData("""{"type":"integer","enum":[1],"x-enumNames":["Active"]}""", "Active")]
    void should_keep_protected_text_and_enum_names(string schema, string value)
    {
        var property = JsonSchema.FromJson($$$"""{"type":"object","properties":{"Payload":{{{schema}}}}}""").Properties["Payload"];

        Project(value, property, new CapturingLogger<EventValueProviderExpressionResolvers>()).ShouldEqual(value);
    }

    static string AssertWarning(CapturingLogger<EventValueProviderExpressionResolvers> logger, string targetType, string inputType)
    {
        var (level, message, state, exception) = logger.Entries.Single();
        level.ShouldEqual(LogLevel.Warning);
        state.Single(field => field.Key == "Name").Value.ShouldEqual("Payload");
        state.Single(field => field.Key == "TargetType").Value.ShouldEqual(targetType);
        state.Single(field => field.Key == "Reason").Value.ShouldEqual(inputType);
        exception.ShouldBeNull();
        return string.Join(' ', state.Select(field => field.Value).Prepend(message));
    }

    object Project(object value, JsonObjectType type, string? format, ILogger<EventValueProviderExpressionResolvers> logger) =>
        Project(value, new JsonSchemaProperty("Payload", new JsonObject(), new JsonSchema()) { Type = type, Format = format }, logger);

    object Project(object value, JsonSchemaProperty property, ILogger<EventValueProviderExpressionResolvers> logger)
    {
        var content = new ExpandoObject();
        ((IDictionary<string, object?>)content)["Payload"] = value;
        var resolvers = new EventValueProviderExpressionResolvers(new TypeFormats(), logger);
        return resolvers.Resolve(property, "Payload")(@event with { Content = content });
    }
}
