// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Schemas;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Projections.Engine.Expressions.EventValues.for_TemplateExpressionResolver;

public class when_resolving_a_template : given.an_appended_event
{
    readonly EventValueProviderExpressionResolvers _resolvers = new(new TypeFormats(), NullLogger<EventValueProviderExpressionResolvers>.Instance);
    readonly JsonSchemaProperty _target = new() { Type = JsonObjectType.String };

    [Theory]
    [InlineData("`${SomethingElse} - ${Something}`", "Forty two - 42")]
    [InlineData("`${SomethingElse}|${Missing}`", "Forty two|")]
    [InlineData("`${$eventSourceId}#${$eventContext(sequenceNumber)}`", "2f005aaf-2f4e-4a47-92ea-63687ef74bd4#0")]
    [InlineData("`${\"text\"}|${true}|$count`", "text|true|$count")]
    [InlineData("`${\"$eventContext(sequenceNumber)\"}`", "$eventContext(sequenceNumber)")]
    [InlineData("`${\"\"}`", "")]
    void should_concatenate_the_parts(string template, string expected) => _resolvers.Resolve(_target, template)(@event).ShouldEqual(expected);

    [Theory]
    [InlineData("`${Something}`", true)]
    [InlineData("Something", false)]
    [InlineData("`${$unknown}`", false)]
    void should_only_claim_templates_with_supported_parts(string expression, bool expected)
    {
        var resolver = new TemplateExpressionResolver([new EventContentExpressionResolver()]);
        resolver.CanResolve(expression).ShouldEqual(expected);
    }

    [Fact]
    void should_read_a_legacy_backtick_named_property()
    {
        ((IDictionary<string, object?>)@event.Content)["`name`"] = "Ada";
        _resolvers.Resolve(_target, "`name`")(@event).ShouldEqual("Ada");
    }

    [Fact]
    void should_refuse_an_object_part()
    {
        ((IDictionary<string, object?>)@event.Content)["details"] = new ExpandoObject();
        var resolve = _resolvers.Resolve(_target, "`${details}`");
        Catch.Exception(() => resolve(@event)).ShouldBeOfExactType<InvalidTemplateExpression>();
    }

    [Theory]
    [InlineData("`${`")]
    [InlineData("`${}`")]
    [InlineData("`${`nested`}`")]
    [InlineData("`${$unknown}`")]
    void should_refuse_an_invalid_template_when_resolving_the_mapping(string template) =>
        Catch.Exception(() => _resolvers.Resolve(_target, template)).ShouldBeOfExactType<InvalidTemplateExpression>();

    [Theory]
    [InlineData(JsonObjectType.Integer, "int32")]
    [InlineData(JsonObjectType.String, "guid")]
    void should_refuse_a_non_string_target(JsonObjectType type, string format) => Catch.Exception(() =>
        _resolvers.Resolve(new JsonSchemaProperty { Type = type, Format = format }, "`${Something}`")).ShouldBeOfExactType<InvalidTemplateExpression>();
}
