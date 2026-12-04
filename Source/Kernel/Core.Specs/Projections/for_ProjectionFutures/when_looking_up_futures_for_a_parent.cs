// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Projections.for_ProjectionFutures.given;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage.Projections;
using Orleans.Core;
using static Cratis.Chronicle.Projections.for_ProjectionFutures.given.a_persisted_futures_store;
using KernelStorage = Cratis.Chronicle.Storage.IStorage;

namespace Cratis.Chronicle.Projections.for_ProjectionFutures;

[PerFactSpecificationLifecycle] // Facts resolve futures and capture writes on the grain under test.
public class when_looking_up_futures_for_a_parent : Specification
{
    static readonly PropertyPath _parentPath = new("parents");
    FuturesTelemetry _telemetry;
    ProjectionFutures _grain;
    IStorage<ProjectionFuturesState> _stateStorage;
    ProjectionFuture _inMemory;
    ProjectionFuture _inMemoryOnly;
    ProjectionFuture _persistedOnly;
    ProjectionFuture _legacyMatch;
    ProjectionFuture _fallbackMatch;

    async Task Establish()
    {
        var key = FuturesTelemetry.Key;
        var persisted = Substitute.For<IProjectionFuturesStorage>();
        var storage = Substitute.For<KernelStorage>();
        storage.GetEventStore(key.EventStore).GetNamespace(key.Namespace).ProjectionFutures.Returns(persisted);
        _telemetry = new();
        (_grain, _stateStorage) = await CreateStore(_telemetry, key, storage);

        _inMemory = ForParent(1, 42, "42");
        _inMemoryOnly = ForParent(8, 42, "42");
        await _grain.AddFuture(_inMemory);
        await _grain.AddFuture(_inMemoryOnly);
        _persistedOnly = ForParent(2, 42, "42");
        _legacyMatch = ForParent(3, "42", null);
        var legacyNonMatch = ForParent(4, 43, null);
        var staleCanonicalKey = ForParent(5, 43, "42");
        var storedInMemoryCopy = _inMemory with { Created = _inMemory.Created.AddSeconds(1) };
        ProjectionFuture[] indexed = [_persistedOnly, _legacyMatch, legacyNonMatch, staleCanonicalKey, storedInMemoryCopy];
        _fallbackMatch = ForParent(6, "042", "042");
        persisted.GetAwaiting(key.ProjectionId, _parentPath, "42").Returns(indexed);
        persisted.GetForProjection(key.ProjectionId).Returns([
            ..indexed,
            _fallbackMatch,
            ForParent(7, 42, null) with { ParentPath = new("otherParents") }
        ]);
    }

    void Destroy() => _telemetry.Dispose();

    [Theory]
    [InlineData("42")]
    [InlineData(null)]
    public async Task should_merge_by_id_and_only_return_futures_whose_parent_matches(string? canonicalKey)
    {
        var awaiting = (await _grain.GetFuturesAwaiting(_parentPath, new Key(42L, ArrayIndexers.NoIndexers), canonicalKey)).ToArray();

        ProjectionFuture[] expected = canonicalKey is null
            ? [_inMemory, _inMemoryOnly, _persistedOnly, _legacyMatch, _fallbackMatch]
            : [_inMemory, _inMemoryOnly, _persistedOnly, _legacyMatch];
        awaiting.Length.ShouldEqual(expected.Length);
        awaiting.Select(future => future.Id).ToHashSet().SetEquals(expected.Select(future => future.Id)).ShouldBeTrue();
        awaiting.Single(future => future.Id == _inMemory.Id).ShouldEqual(_inMemory);
    }

    [Fact]
    public async Task should_resolve_a_future_that_was_only_persisted()
    {
        ProjectionFutureId[] resolved = [];
        _stateStorage.WriteStateAsync().Returns(Task.CompletedTask).AndDoes(_ =>
            resolved = _stateStorage.State.ResolvedFutures.Select(future => future.Id).ToArray());
        await _grain.GetFuturesAwaiting(_parentPath, new Key(42L, ArrayIndexers.NoIndexers), "42");

        await _grain.ResolveFuture(_persistedOnly.Id);

        resolved.ShouldContainOnly(_persistedOnly.Id);
    }

    [Fact]
    public async Task should_give_adopted_futures_the_projection_event_store_and_namespace()
    {
        var awaiting = await _grain.GetFuturesAwaiting(_parentPath, new Key(42L, ArrayIndexers.NoIndexers), "42");

        var context = awaiting.Single(future => future.Id == _persistedOnly.Id).Event.Context;
        context.EventStore.ShouldEqual(FuturesTelemetry.Key.EventStore);
        context.Namespace.ShouldEqual(FuturesTelemetry.Key.Namespace);
    }

    static ProjectionFuture ForParent(ulong sequence, object key, string? canonicalKey) => Future(sequence, 1) with
    {
        ParentPath = _parentPath,
        ParentKey = new Key(key, ArrayIndexers.NoIndexers),
        CanonicalParentKey = canonicalKey
    };
}
