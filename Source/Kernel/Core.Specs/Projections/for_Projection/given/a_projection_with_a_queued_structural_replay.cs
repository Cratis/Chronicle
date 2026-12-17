// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Projections.Engine;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Chronicle.Projections.for_Projection.given;

public class a_projection_with_a_queued_structural_replay : a_projection_grain_with_replay_on_definition_change
{
    void Establish() => _silo.ServiceProvider.GetRequiredService<IProjectionDefinitionComparer>()
        .Compare(Arg.Any<ProjectionKey>(), Arg.Any<ProjectionDefinition>(), Arg.Any<ProjectionDefinition>())
        .Returns(ProjectionDefinitionCompareResult.Different, ProjectionDefinitionCompareResult.Same);

    protected bool LoggedSupersededChange()
    {
        var logger = new Cratis.Chronicle.given.CapturingLogger<Projection>();
        logger.DefinitionChangeSuperseded(_definition.Identifier, EventStoreNamespaceName.Default);
        var superseded = logger.Entries.Single().State;
        return _projectionLogger.Entries.Any(entry => entry.State.SequenceEqual(superseded));
    }
}
