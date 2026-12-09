// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Concepts.Projections.Graphs;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Projections.Engine.DeclarationLanguage.CodeGeneration;

public class when_generating_template_mappings : given.a_projection_to_generate
{
    readonly LanguageService _language = new(new Generator(), given.ProjectionCodeGenerators.All());

    void Establish()
    {
        var from = _definition.From.ToDictionary();
        var eventType = CreateEventType("EmployeeHired");
        from[eventType] = new FromDefinition(new Dictionary<PropertyPath, string> { ["FirstName"] = "`${firstName} ${lastName}`" }, from[eventType].Key, null);
        _definition = _definition with { From = from };
    }

    [Fact]
    void should_use_clr_paths_with_the_csharp_fluent_template_api() => _language.GenerateDeclarativeCode(_definition, _readModelDefinition)
        .ShouldContain("ToTemplate(\"${FirstName} ${LastName}\")");

    [Fact]
    void should_use_clr_paths_with_the_csharp_model_bound_template_api() => _language.GenerateModelBoundCode(_definition, _readModelDefinition)
        .ShouldContain("SetFromTemplate<EmployeeHired>(\"${FirstName} ${LastName}\")");

    [Theory]
    [InlineData(true, "`${firstName}`")]
    [InlineData(false, "$setOnce(`${firstName}`)")]
    void should_name_graph_template_mappings_as_unsupported(bool node, string expression)
    {
        var properties = new Dictionary<string, string> { ["name"] = expression };
        var nodes = new Dictionary<string, GraphNodeProjectionDefinition>();
        var edges = new Dictionary<string, GraphEdgeProjectionDefinition>();
        if (node)
        {
            nodes["Person"] = new(new Dictionary<string, GraphNodeFromDefinition> { ["Changed+1"] = new("$eventSourceId", properties) }, new Dictionary<string, GraphNodeRemovedWithDefinition>());
        }
        else
        {
            edges["ReportsTo"] = new(new Dictionary<string, GraphEdgeFromDefinition> { ["Changed+1"] = new("$eventSourceId", "managerId", null, properties) }, new Dictionary<string, GraphEdgeRemovedWithDefinition>());
        }

        var error = Catch.Exception(() => _language.GenerateDeclarativeCode(_definition with { Graph = new(nodes, edges) }, _readModelDefinition));
        error.ShouldBeOfExactType<ProjectionCodeGenerationNotSupported>();
        error!.Message.ShouldContain("template mappings in graph nodes or edges");
    }

    [Theory]
    [InlineData(ProjectionCodeLanguage.TypeScript, ProjectionCodeStyle.Declarative)]
    [InlineData(ProjectionCodeLanguage.TypeScript, ProjectionCodeStyle.ModelBound)]
    [InlineData(ProjectionCodeLanguage.Kotlin, ProjectionCodeStyle.Declarative)]
    [InlineData(ProjectionCodeLanguage.Elixir, ProjectionCodeStyle.Declarative)]
    [InlineData(ProjectionCodeLanguage.Elixir, ProjectionCodeStyle.ModelBound)]
    void should_refuse_template_mappings_without_a_client_api(ProjectionCodeLanguage language, ProjectionCodeStyle style)
    {
        var error = Catch.Exception(() =>
        {
            _ = style == ProjectionCodeStyle.Declarative
                ? _language.GenerateDeclarativeCode(_definition, _readModelDefinition, language)
                : _language.GenerateModelBoundCode(_definition, _readModelDefinition, language);
        });
        error.ShouldBeOfExactType<ProjectionCodeGenerationNotSupported>();
    }
}
