// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.ReadModels;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.ReadModels;

/// <summary>
/// Answers whether the containers replays moved former versions of a read model aside to exist.
/// </summary>
internal static class RevertContainers
{
    /// <summary>
    /// Ask the sink of a read model whether a revert container exists.
    /// </summary>
    /// <param name="storage">The <see cref="IStorage"/> to get the sink from.</param>
    /// <param name="eventStore">The <see cref="EventStoreName"/> the read model belongs to.</param>
    /// <param name="namespace">The <see cref="EventStoreNamespaceName"/> the replay ran in.</param>
    /// <param name="readModel">The <see cref="ReadModelDefinition"/> that was replayed.</param>
    /// <param name="revertContainerName">The <see cref="ReadModelContainerName"/> of the revert container.</param>
    /// <returns>The <see cref="ContainerPresence"/>, which is <see cref="ContainerPresence.Unknown"/> for a sink that can not tell.</returns>
    /// <remarks>
    /// A graph is rebuilt in place, so a replay of one never leaves a revert container.
    /// </remarks>
    internal static async Task<ContainerPresence> PresenceOf(
        IStorage storage,
        EventStoreName eventStore,
        EventStoreNamespaceName @namespace,
        ReadModelDefinition readModel,
        ReadModelContainerName revertContainerName)
    {
        if (SinkConfigurationRules.IsGraph(readModel.Sink.Type))
        {
            return ContainerPresence.Missing;
        }

        var sink = await storage.GetEventStore(eventStore).GetNamespace(@namespace).Sinks.GetWithoutProvisioning(readModel);
        return await sink.GetContainerPresence(revertContainerName);
    }

    /// <summary>
    /// Record the version an abandoned replay moved aside, if it got as far as promoting the rebuilt read model before it was abandoned.
    /// </summary>
    /// <param name="storage">The <see cref="IStorage"/> to get the sink from.</param>
    /// <param name="grainFactory">The <see cref="IGrainFactory"/> to get the <see cref="IReadModelReplayManager"/> from.</param>
    /// <param name="key">The <see cref="ObserverKey"/> of the observer that replayed.</param>
    /// <param name="readModel">The <see cref="ReadModelDefinition"/> that was replayed.</param>
    /// <param name="context">The <see cref="ReplayContext"/> of the abandoned replay.</param>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// Only when the sink says the container is there: most abandoned replays never promoted, and a sink that can not tell would have
    /// every one of them recorded.
    /// </remarks>
    internal static async Task RecordIfPromoted(
        IStorage storage,
        IGrainFactory grainFactory,
        ObserverKey key,
        ReadModelDefinition readModel,
        ReplayContext context)
    {
        if (await PresenceOf(storage, key.EventStore, key.Namespace, readModel, context.RevertContainerName) == ContainerPresence.Present)
        {
            await grainFactory.GetReadModelReplayManager(key.EventStore, key.Namespace, readModel.Identifier).Replayed(key.ObserverId, context);
        }
    }
}
