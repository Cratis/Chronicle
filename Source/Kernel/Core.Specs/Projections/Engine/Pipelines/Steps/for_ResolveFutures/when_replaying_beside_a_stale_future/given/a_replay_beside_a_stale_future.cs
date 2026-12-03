// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_ResolveFutures.given;
using Cratis.Chronicle.Projections.for_ProjectionFutures.given;
using Cratis.Chronicle.Properties;
using Orleans.TestKit;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_ResolveFutures.when_replaying_beside_a_stale_future.given;

/// <summary>
/// Runs the same history (child, then parent) twice under the current definition: once beside a future that the
/// previous definition parked, and once from an empty pending set.
/// </summary>
public abstract class a_replay_beside_a_stale_future : deferred_child_events
{
    protected ReplayOutcome _stale;
    protected ReplayOutcome _clean;
    readonly FuturesTelemetry _telemetry = new();

    protected abstract PropertyPath PreviousChildPath { get; }

    protected abstract PropertyPath CurrentChildPath { get; }

    protected override PropertyPath ChildrenPath => CurrentChildPath;

    protected async Task ReplayBesideStaleAndFromEmpty()
    {
        var staleStore = await CreateFuturesStore("stale");
        var cleanStore = await CreateFuturesStore("clean");

        // The old definition parks a real future under the previous path, as StoreFutures would persist it.
        var previous = await CreateRun(PreviousChildPath, staleStore);
        await previous.Process(Child());

        var staleReplay = await CreateRun(CurrentChildPath, staleStore);
        _stale = await Replay(staleReplay, staleStore);

        var cleanReplay = await CreateRun(CurrentChildPath, cleanStore);
        _clean = await Replay(cleanReplay, cleanStore);
    }

    void Destroy() => _telemetry.Dispose();

    static AppendedEvent Child() => Event(_childAdded, 1, new { id = "child-1", name = "Child", email = "child@example.com" });

    async Task<IProjectionFuturesStore> CreateFuturesStore(string name)
    {
        var silo = new TestKitSilo();
        silo.AddService(_telemetry.Metrics);
        var grain = await silo.CreateGrainAsync<ProjectionFutures>(new ProjectionFuturesKey($"projection-{name}", "store", "namespace").ToString());
        return new ProjectionFuturesStore(grain);
    }

    async Task<ReplayOutcome> Replay(DeferredChildRun run, IProjectionFuturesStore store)
    {
        await run.Process(Child());
        var afterChild = Describe(await store.GetFutures());
        var context = await run.Process(Event(_rootCreated, 2, new { name = "Root" }));
        var children = await run.StoredChildren(context.Key, CurrentChildPath);
        var afterParent = Describe(await store.GetFutures());
        return new(afterChild, string.Join(',', children.Select(_ => (string)_["id"]!)), afterParent);
    }

    static string Describe(IEnumerable<ProjectionFuture> futures) =>
        string.Join(',', futures.Select(_ => $"{_.ChildPath}@{_.Event.Context.SequenceNumber}"));

    protected record ReplayOutcome(string PendingAfterChild, string ChildIds, string PendingAfterParent);
}
