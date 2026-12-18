// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Projections.Engine.Expressions.EventValues;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Projections.Engine.DeclarationLanguage.for_LanguageService;

public class when_projecting_a_template : given.a_runtime_language_service
{
    const string Mapping = "from Changed\n  name = `${name} (${entry})`";

    [Fact]
    async Task should_join_two_properties_and_a_literal()
    {
        await Compile(Mapping, includeEventSchemas: true);
        var state = (IDictionary<string, object?>)Project(new { name = "Ada", entry = "x" }, new ExpandoObject()).CurrentState;
        state["name"].ShouldEqual("Ada (x)");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    async Task should_use_empty_text_for_an_absent_or_null_part(bool absent)
    {
        await Compile(Mapping, includeEventSchemas: true);
        object payload = absent ? new { name = "Ada" } : new { name = "Ada", entry = (string?)null };
        var state = (IDictionary<string, object?>)Project(payload, new ExpandoObject()).CurrentState;
        state["name"].ShouldEqual("Ada ()");
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"age\":0}")]
    async Task should_write_zero_for_an_explicit_or_defaulted_number(string payload)
    {
        await Compile("from Changed\n  name = `Age: ${age}`", includeEventSchemas: true);
        var content = new ExpandoObjectConverter(new TypeFormats()).ToExpandoObject(JsonNode.Parse(payload)!.AsObject(), _schemas[0].Schema);
        var state = (IDictionary<string, object?>)Project(content, new ExpandoObject()).CurrentState;
        state["name"].ShouldEqual("Age: 0");
    }

    [Fact]
    async Task should_keep_the_first_rendered_template_when_setting_once()
    {
        await Compile("from Changed\n  set once name = `First: ${name}`", includeEventSchemas: true);
        var state = Project(new { name = "Ada" }, new ExpandoObject()).CurrentState;
        state = Project(new { name = "Grace" }, state).CurrentState;
        ((IDictionary<string, object?>)state)["name"].ShouldEqual("First: Ada");
    }

    [Fact]
    async Task should_project_template_text_without_holes()
    {
        await Compile("from Changed\n  name = `fixed text`");
        var state = (IDictionary<string, object?>)Project(new { name = "Ada" }, new ExpandoObject()).CurrentState;
        state["name"].ShouldEqual("fixed text");
    }

    [Theory]
    [InlineData("`before${null}after`", "beforeafter")]
    [InlineData("`${null}`", "")]
    async Task should_render_a_null_literal_hole_as_empty_text(string template, string expected)
    {
        await Compile($"from Changed\n  name = {template}", includeEventSchemas: true);
        var state = (IDictionary<string, object?>)Project(new { name = "Ada" }, new ExpandoObject()).CurrentState;
        state["name"].ShouldEqual(expected);
    }

    [Theory]
    [InlineData("`${details}`")]
    [InlineData("$setOnce(`${tags}`)")]
    async Task should_refuse_non_scalar_holes_in_stored_definitions_when_constructing_the_projection(string mapping)
    {
        await Compile(Mapping, includeEventSchemas: true);
        var from = _definition.From.ToDictionary();
        var type = _schemas[0].Type;
        from[type] = from[type] with { Properties = new Dictionary<PropertyPath, string> { ["name"] = mapping } };
        var error = await Catch.Exception(() => _factory.Create(_eventStore, _namespace, _definition with { From = from }, _readModel, _schemas));
        error.ShouldBeOfExactType<InvalidTemplateExpression>();
    }

    [Theory]
    [InlineData("all", "name = `fixed text`")]
    [InlineData("every", "set once name = `${$eventSourceId}`")]
    void should_refuse_templates_in_blocks_that_apply_to_every_event(string block, string mapping) => _language.Compile(
        $"projection Alerts => Alert\n  {block}\n    {mapping}", ProjectionOwner.Client, [], [])
        .Match(_ => false, errors => errors.Errors.Count == 1).ShouldBeTrue();

    [Theory]
    [InlineData("`${$eventSourceId}`")]
    [InlineData("$setOnce(`${$eventSourceId}`)")]
    async Task should_refuse_templates_in_stored_every_event_mappings(string mapping)
    {
        await Compile(Mapping, includeEventSchemas: true);
        var every = _definition.FromEvery with { Properties = new Dictionary<PropertyPath, string> { ["name"] = mapping } };
        var error = await Catch.Exception(() => _factory.GetPlan(_eventStore, _definition with { FromEvery = every }, _readModel));
        error.ShouldBeOfExactType<InvalidTemplateExpression>();
    }

    [Theory]
    [InlineData("age", "name")]
    [InlineData("token", "name")]
    [InlineData("name", "details")]
    [InlineData("name", "tags")]
    [InlineData("name", "unknown")]
    void should_refuse_an_invalid_mapping(string target, string source) => _language.Compile(
        $"projection Alerts => Alert\n  from Changed\n    {target} = `${{{source}}}`", ProjectionOwner.Client, [_readModel], _schemas)
        .Match(_ => false, errors => errors.Errors.Count > 0).ShouldBeTrue();
}
