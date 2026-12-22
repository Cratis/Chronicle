// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.Engine.DeclarationLanguage.for_ModelBoundCodeGenerator.when_generating;

public class with_a_set_once_event_source_id_mapping : CodeGeneration.given.generated_schema_code
{
    const string Declaration = """
        projection Order => Proof.Pdl.Order
          from OrderPlaced
            set once InitialSource = $eventSourceId
        """;

    Contracts.Projections.ProjectionDefinition _modelBound;
    Contracts.Projections.ProjectionDefinition _declarative;

    void Establish() => UseSchema("""
        { "title": "Order", "type": "object", "properties": {
          "Id": { "type": "string", "format": "uuid" },
          "InitialSource": { "type": "string", "format": "uuid" }
        } }
        """);

    void Because()
    {
        _result = GenerateModelBound(Declaration);
        var assembly = CompileGenerated(GenerateDeclarative(Declaration), _result);
        _modelBound = CodeGeneration.given.generated_projection_definitions.ModelBound(assembly);
        _declarative = CodeGeneration.given.generated_projection_definitions.Declarative(assembly);
    }

    [Fact] void should_emit_the_event_source_id_attribute_set_once() => _result.ShouldContain("[SetFromEventSourceId<OrderPlaced>(SetOnce = true)]");
    [Fact] void should_set_the_event_source_id_once_in_the_declarative_export() => GenerateDeclarative(Declaration).ShouldContain(".SetOnce(m => m.InitialSource).ToEventSourceId()");
    [Fact] void should_round_trip_the_set_once_expression() => _modelBound.From.Single().Value.Properties["initialSource"].ShouldEqual("$setOnce($eventSourceId)");
    [Fact] void should_match_the_declarative_mappings() => _modelBound.From.Single().Value.Properties.ShouldContainOnly(_declarative.From.Single().Value.Properties.ToArray());
}
