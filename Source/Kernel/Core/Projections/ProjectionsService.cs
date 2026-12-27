// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Projections.Engine;
using Cratis.Chronicle.Projections.Engine.Pipelines;
using Cratis.Chronicle.ReadModels;
using Cratis.Monads;
using Microsoft.Extensions.Logging;
using IEngineProjectionsManager = Cratis.Chronicle.Projections.Engine.IProjectionsManager;

namespace Cratis.Chronicle.Projections;

/// <summary>
/// Represents an implementation of <see cref="IProjectionsService"/>.
/// </summary>
/// <param name="grainId"><see cref="GrainId"/> for the grain.</param>
/// <param name="silo"><see cref="Silo"/> the grain belongs to.</param>
/// <param name="grainFactory"><see cref="IGrainFactory"/> for creating grains.</param>
/// <param name="projections"><see cref="Engine.IProjectionsManager"/> for managing projections.</param>
/// <param name="projectionPipelines"><see cref="IProjectionPipelineManager"/> for managing projection pipelines.</param>
/// <param name="watchGates"><see cref="IProjectionWatchGates"/> that tell whether a projection is watched.</param>
/// <param name="loggerFactory"><see cref="ILoggerFactory"/> for creating loggers.</param>
/// <param name="announcedReadModels">The <see cref="IAnnouncedReadModels"/> of this server; nothing is announced when omitted.</param>
[ImplicitChannelSubscription]
public class ProjectionsService(
    GrainId grainId,
    Silo silo,
    IGrainFactory grainFactory,
    IEngineProjectionsManager projections,
    IProjectionPipelineManager projectionPipelines,
    IProjectionWatchGates watchGates,
    ILoggerFactory loggerFactory,
    IAnnouncedReadModels? announcedReadModels = null) : GrainService(grainId, silo, loggerFactory), IProjectionsService
{
    /// <inheritdoc/>
    public async Task<Result<ProjectionRegistrationError>> Register(EventStoreName eventStore, IEnumerable<ProjectionDefinition> definitions)
    {
        var definitionList = definitions.ToList();

        // Taken before the definitions are read, so an overlapping registration that read older ones never replaces newer ones.
        var ticket = announcedReadModels?.Begin() ?? 0;
        var readModelDefinitions = await grainFactory.GetReadModelsManager(eventStore).GetDefinitions();
        var namespaces = grainFactory.GetGrain<INamespaces>(eventStore);
        var allNamespaces = (await namespaces.GetAll()).ToList();
        var result = await projections.Register(eventStore, definitionList, readModelDefinitions, allNamespaces);
        var registeredDefinitions = result.TryGetError(out var error)
            ? definitionList.Where(definition => !error.Failures.ContainsKey(definition.Identifier))
            : definitionList;

        EvictProjectionPipelines(eventStore, registeredDefinitions, allNamespaces);
        announcedReadModels?.Set(ticket, eventStore, readModelDefinitions);
        return result;
    }

    /// <inheritdoc/>
    public async Task Unregister(EventStoreName eventStore, ProjectionId projectionId)
    {
        var namespaces = grainFactory.GetGrain<INamespaces>(eventStore);
        var allNamespaces = await namespaces.GetAll();

        projections.Evict(eventStore, projectionId);
        foreach (var @namespace in allNamespaces)
        {
            projectionPipelines.EvictFor(eventStore, @namespace, projectionId);
        }
    }

    /// <inheritdoc/>
    public async Task NamespaceAdded(EventStoreName eventStore, EventStoreNamespaceName @namespace)
    {
        var readModelDefinitions = await grainFactory.GetGrain<IReadModelsManager>(eventStore).GetDefinitions();
        await projections.AddNamespace(eventStore, @namespace, readModelDefinitions);
    }

    /// <inheritdoc/>
    public Task SetWatchState(EventStoreName eventStore, EventStoreNamespaceName @namespace, ObserverId projection, bool isWatched)
    {
        var key = new ProjectionChangesetNotifierKey(projection, eventStore, @namespace);
        if (isWatched)
        {
            watchGates.Open(key);
        }
        else
        {
            watchGates.Close(key);
        }

        return Task.CompletedTask;
    }

    void EvictProjectionPipelines(EventStoreName eventStore, IEnumerable<ProjectionDefinition> definitions, IEnumerable<EventStoreNamespaceName> allNamespaces)
    {
        foreach (var definition in definitions)
        {
            foreach (var @namespace in allNamespaces)
            {
                projectionPipelines.EvictFor(eventStore, @namespace, definition.Identifier);
            }
        }
    }
}
