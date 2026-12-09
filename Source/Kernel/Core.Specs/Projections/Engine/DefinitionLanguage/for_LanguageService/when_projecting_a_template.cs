// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Projections;

namespace Cratis.Chronicle.Projections.Engine.DeclarationLanguage.for_LanguageService;

public class when_projecting_a_template : given.a_runtime_language_service
{
    const string Mapping = "from Changed\n  name = `${name} (${entry})`";

    [Fact]
    async Task should_join_two_properties_and_a_literal()
    {
        await Compile(Mapping);
        var state = (IDictionary<string, object?>)Project(new { name = "Ada", entry = "x" }, new ExpandoObject()).CurrentState;
        state["name"].ShouldEqual("Ada (x)");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    async Task should_use_empty_text_for_an_absent_or_null_part(bool absent)
    {
        await Compile(Mapping);
        object payload = absent ? new { name = "Ada" } : new { name = "Ada", entry = (string?)null };
        var state = (IDictionary<string, object?>)Project(payload, new ExpandoObject()).CurrentState;
        state["name"].ShouldEqual("Ada ()");
    }

    [Theory]
    [InlineData("age", "name")]
    [InlineData("name", "unknown")]
    void should_refuse_an_invalid_mapping(string target, string source) => _language.Compile(
        $"projection Alerts => Alert\n  from Changed\n    {target} = `${{{source}}}`", ProjectionOwner.Client, [_readModel], _schemas)
        .Match(_ => false, errors => errors.Errors.Count > 0).ShouldBeTrue();
}
