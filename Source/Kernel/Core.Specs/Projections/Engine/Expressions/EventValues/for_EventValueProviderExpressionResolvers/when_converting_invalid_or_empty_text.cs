// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Text.Json.Nodes;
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
    void should_retain_unreadable_text_and_log_only_the_property_and_types(string text, JsonObjectType type, string? format, string expectedType)
    {
        var logger = Substitute.For<ILogger<EventValueProviderExpressionResolvers>>();
        logger.IsEnabled(Arg.Any<LogLevel>()).Returns(true);

        Project(text, type, format, logger).ShouldEqual(text);

        var arguments = logger.ReceivedCalls().Single(call => call.GetMethodInfo().Name == nameof(ILogger.Log)).GetArguments();
        var log = arguments[2]!.ToString()!;
        log.ShouldContain("Payload");
        log.ShouldContain(expectedType);
        log.ShouldContain(nameof(String));
        log.ShouldNotContain(text);
        arguments[3].ShouldBeNull();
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
    void should_project_empty_text_as_null_for_non_text_targets(JsonObjectType type, string? format) =>
        Project(string.Empty, type, format, Substitute.For<ILogger<EventValueProviderExpressionResolvers>>()).ShouldBeNull();

    object Project(string text, JsonObjectType type, string? format, ILogger<EventValueProviderExpressionResolvers> logger)
    {
        var content = new ExpandoObject();
        ((IDictionary<string, object?>)content)["Payload"] = text;
        var property = new JsonSchemaProperty("Payload", new JsonObject(), new JsonSchema()) { Type = type, Format = format };
        var resolvers = new EventValueProviderExpressionResolvers(new TypeFormats(), logger);
        return resolvers.Resolve(property, "Payload")(@event with { Content = content });
    }
}
