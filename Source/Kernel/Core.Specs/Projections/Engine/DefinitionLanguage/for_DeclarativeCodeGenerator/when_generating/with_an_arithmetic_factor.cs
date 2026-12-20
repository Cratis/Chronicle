// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Projections.Engine.DeclarationLanguage.for_DeclarativeCodeGenerator.when_generating;

public class with_an_arithmetic_factor : given.a_declarative_code_generator
{
    void Establish()
    {
        var properties = new Dictionary<string, JsonSchemaProperty>
        {
            ["Id"] = new JsonSchemaProperty { Type = JsonObjectType.String },
            ["Total"] = new JsonSchemaProperty { Type = JsonObjectType.Number },
            ["Items"] = new JsonSchemaProperty { Type = JsonObjectType.Number }
        };

        _readModelDefinition = CreateReadModelDefinition("Order", properties);

        var from = new Dictionary<EventType, FromDefinition>
        {
            [CreateEventType("ItemAdded")] = new FromDefinition(
                new Dictionary<PropertyPath, string>
                {
                    [new PropertyPath("Total")] = $"{WellKnownExpressions.Add}(quantity * unitPrice)",
                    [new PropertyPath("Items")] = $"{WellKnownExpressions.Add}(quantity)"
                },
                new PropertyExpression(WellKnownExpressions.EventSourceId),
                null),
            [CreateEventType("ItemPriced")] = new FromDefinition(
                new Dictionary<PropertyPath, string>
                {
                    [new PropertyPath("Total")] = $"{WellKnownExpressions.Subtract}(quantity * unitPrice)"
                },
                new PropertyExpression(WellKnownExpressions.EventSourceId),
                null)
        };

        _definition = CreateProjectionDefinition("OrderProjection", _readModelDefinition.Identifier, from: from);
    }

    void Because() => _result = _generator.Generate(_definition, _readModelDefinition).ToFullString();

    [Fact] void should_explain_the_factor_as_not_expressible() => _result.ShouldContain("Not expressible with the declarative builder: add on 'Total' by a factor ('quantity * unitPrice')");
    [Fact] void should_not_emit_the_factor_as_an_event_property() => _result.ShouldNotContain("e.quantity * unitPrice");
    [Fact] void should_keep_an_ordinary_add() => _result.ShouldContain(".Add(m => m.Items).With(e => e.quantity)");
    [Fact] void should_give_a_block_with_only_explanations_an_empty_body() => string.Concat(_result.Where(_ => !char.IsWhiteSpace(_))).ShouldContain(".From<ItemPriced>(_=>{/*");
}
