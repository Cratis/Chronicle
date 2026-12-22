// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Projections.Engine;
using Cratis.Chronicle.Storage.Projections;

namespace Cratis.Chronicle.Projections.for_ProjectionsManager.when_registering_with_version;

public class and_the_authoritative_lookup_is_cancelled : given.a_projections_manager_grain
{
    IProjectionDefinitionsStorage _definitions;
    ProjectionDefinition _incoming;
    Exception _failure;

    void Establish()
    {
        _definitions = Substitute.For<IProjectionDefinitionsStorage>();
        _eventStoreStorage.Projections.Returns(_definitions);
        _incoming = CreateDefinition("projection", "model") with { Version = "1.0.0" };
        _state.Projections = [_incoming];
        _definitions.TrySetVersion(Arg.Any<ProjectionId>(), Arg.Any<string?>(), Arg.Any<string?>()).Returns(false);
        _definitions.FindOrDefault(Arg.Any<ProjectionId>()).Returns(Task.FromException<ProjectionDefinition?>(new OperationCanceledException()));
        _definitionComparer.Compare(Arg.Any<ProjectionKey>(), Arg.Any<ProjectionDefinition>(), Arg.Any<ProjectionDefinition>())
            .Returns(ProjectionDefinitionCompareResult.Same);
    }

    async Task Because() => _failure = await Catch.Exception(() => _grain.Register([_incoming], version: "1.1.0"));

    [Fact] void should_let_the_cancellation_through() => (_failure is OperationCanceledException).ShouldBeTrue();
    [Fact] void should_not_fall_back_to_a_plain_read() => _definitions.DidNotReceive().Has(Arg.Any<ProjectionId>());
}
