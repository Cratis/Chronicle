// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Projections.Engine.DeclarationLanguage;

namespace Cratis.Chronicle.Projections.for_ProjectionsManager.when_getting_declarations;

public class and_a_projection_cannot_be_declared : given.a_projections_manager_grain
{
    ProjectionWithDeclaration[] _declarations;

    void Establish()
    {
        _state.Projections = [CreateDefinition("the-projection", "the-read-model")];
        _readModelDefinitions = [CreateReadModelDefinition("the-read-model")];
        _languageService
            .Generate(Arg.Any<ProjectionDefinition>(), Arg.Any<ReadModelDefinition>())
            .Returns(_ => throw new UnexpressibleProjectionDefinition("the-projection", nameof(FromEveryDefinition.UnmatchedJoinFallback)));
    }

    async Task Because() => _declarations = [.. await _grain.GetProjectionDeclarations()];

    [Fact] void should_list_the_projection() => _declarations.Single().Identifier.Value.ShouldEqual("the-projection");
    [Fact] void should_have_no_declaration() => _declarations.Single().Declaration.Value.ShouldBeEmpty();
    [Fact] void should_say_why_the_declaration_is_unavailable() => _declarations.Single().DeclarationUnavailableReason.ShouldNotBeNull();
}
