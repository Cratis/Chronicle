// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.Engine.DeclarationLanguage.for_Generator.when_generating;

public class with_unmatched_join_fallback : given.a_generator
{
    string _withFallbackOff;
    string _withoutSetting;
    Exception _exception;

    void Because()
    {
        var readModel = CreateReadModelDefinition("MyReadModel", schemaTitle: null);
        var definition = CreateProjectionDefinition("MyProjection", readModel.Identifier);
        _withoutSetting = _generator.Generate(definition, readModel);
        _withFallbackOff = _generator.Generate(definition with { FromEvery = definition.FromEvery with { UnmatchedJoinFallback = false } }, readModel);
        _exception = Catch.Exception(() => _generator.Generate(definition with { FromEvery = definition.FromEvery with { UnmatchedJoinFallback = true } }, readModel));
    }

    [Fact] void should_generate_identical_output_when_the_fallback_is_off() => _withFallbackOff.ShouldEqual(_withoutSetting);
    [Fact] void should_reject_a_definition_with_the_fallback_on() => _exception.ShouldBeOfExactType<UnexpressibleProjectionDefinition>();
}
