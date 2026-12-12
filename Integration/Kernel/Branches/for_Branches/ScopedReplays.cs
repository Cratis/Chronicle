// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage;

namespace Cratis.Chronicle.Kernel.Integration.Branches.for_Branches;

/// <summary>
/// Replays projections in a rehearsal or branch, and tells whether a rehearsal or branch holds its own version of an instance.
/// </summary>
/// <param name="services">The <see cref="IServiceProvider"/> of the kernel.</param>
/// <param name="eventStore">The client <see cref="IEventStore"/> of the rehearsal or branch.</param>
/// <param name="projectionId">The identifier of the projection.</param>
public class ScopedReplays(IServiceProvider services, IEventStore eventStore, string projectionId)
{
    static readonly TimeSpan _timeout = TimeSpan.FromSeconds(60);

    Cratis.Chronicle.Observation.IObserver Observer => services.GetRequiredService<IGrainFactory>().GetGrain<Cratis.Chronicle.Observation.IObserver>(
        new ObserverKey(projectionId, eventStore.Name.Value, eventStore.Namespace.Value, EventSequenceId.Log));

    /// <summary>
    /// Replay the projection in the rehearsal or branch.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    public Task Replay() => Observer.Replay();

    /// <summary>
    /// Check whether the rehearsal or branch holds its own version of an instance, rather than reading its origin's through.
    /// </summary>
    /// <param name="id">The identifier of the instance.</param>
    /// <returns>True when its own container holds the instance.</returns>
    public async Task<bool> HoldsItsOwn(string id)
    {
        var storage = services.GetRequiredService<IStorage>().GetEventStore(new Concepts.EventStoreName(eventStore.Name.Value));
        var scope = BranchScope.FromNamespace(new Concepts.EventStoreNamespaceName(eventStore.Namespace.Value))!;
        var definition = (await storage.ReadModels.GetAll()).Single(_ => _.ObserverIdentifier.Value == projectionId);
        var container = new Concepts.ReadModels.ReadModelContainerName(scope.Suffix.Apply(definition.ContainerName.Value));
        var sink = await storage.GetNamespace(scope.Namespace).Sinks.GetWithoutProvisioning(definition with { ContainerName = container });
        return await sink.FindInPrimaryOrDefault(new Key(id, ArrayIndexers.NoIndexers)) is not null;
    }

    /// <summary>
    /// Read an instance until it satisfies a condition.
    /// </summary>
    /// <typeparam name="TReadModel">The type of read model.</typeparam>
    /// <param name="read">Reads the instance.</param>
    /// <param name="condition">The condition.</param>
    /// <returns>The instance, or the last one read when the condition never held.</returns>
    public static async Task<TReadModel?> WaitFor<TReadModel>(Func<Task<TReadModel>> read, Func<TReadModel, bool> condition)
        where TReadModel : class
    {
        var deadline = DateTime.UtcNow + _timeout;
        TReadModel? last = null;
        while (DateTime.UtcNow < deadline)
        {
            last = await read();
            if (last is not null && condition(last))
            {
                return last;
            }

            // Task.Delay: poll interval while waiting for the read model to be rebuilt, bounded by the deadline.
            await Task.Delay(100);
        }

        return last;
    }

    /// <summary>
    /// Wait until the projection of the rehearsal or branch is no longer replaying and a condition holds.
    /// </summary>
    /// <param name="condition">The condition telling the replay has rebuilt the read model.</param>
    /// <returns>Awaitable task.</returns>
    /// <exception cref="TimeoutException">The replay did not finish in time.</exception>
    public async Task WaitTillReplayed(Func<Task<bool>> condition)
    {
        var deadline = DateTime.UtcNow + _timeout;
        while (DateTime.UtcNow < deadline)
        {
            var state = await Observer.GetState();
            if (!state.IsReplaying && state.RunningState == ObserverRunningState.Active && await condition())
            {
                return;
            }

            // Task.Delay: poll interval while waiting for the replay job, bounded by the deadline.
            await Task.Delay(100);
        }

        throw new TimeoutException($"The projection '{projectionId}' in '{eventStore.Namespace}' did not finish replaying.");
    }
}
