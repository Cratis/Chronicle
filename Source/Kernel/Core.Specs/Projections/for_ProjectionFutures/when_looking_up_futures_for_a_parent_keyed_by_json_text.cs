// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Projections.for_ProjectionFutures.given;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage.Projections;
using static Cratis.Chronicle.Projections.for_ProjectionFutures.given.a_persisted_futures_store;
using KernelStorage = Cratis.Chronicle.Storage.IStorage;

namespace Cratis.Chronicle.Projections.for_ProjectionFutures;

public class when_looking_up_futures_for_a_parent_keyed_by_json_text : Specification
{
    const string Stored = """{"a":1,"b":2}""";
    const string Equivalent = """{"b":2,"a":1}""";
    static readonly PropertyPath _parentPath = new("parents");
    FuturesTelemetry _telemetry;
    ProjectionFutures _grain;
    ProjectionFuture _sameText;
    ProjectionFuture _differentText;
    ProjectionFuture _materializedText;
    HashSet<ProjectionFutureId> _awaiting;

    async Task Establish()
    {
        var key = FuturesTelemetry.Key;
        var persisted = Substitute.For<IProjectionFuturesStorage>();
        persisted.GetForProjection(key.ProjectionId).Returns(Task.FromResult<IEnumerable<ProjectionFuture>>([]));
        var storage = Substitute.For<KernelStorage>();
        storage.GetEventStore(key.EventStore).GetNamespace(key.Namespace).ProjectionFutures.Returns(persisted);
        _telemetry = new();
        (_grain, _) = await CreateStore(_telemetry, key, storage);

        _sameText = ForParent(1, Stored);
        _differentText = ForParent(2, Equivalent);
        _materializedText = ForParent(3, JsonSerializer.Deserialize<object>(JsonSerializer.Serialize(Stored))!);
        await _grain.AddFuture(_sameText);
        await _grain.AddFuture(_differentText);
        await _grain.AddFuture(_materializedText);
    }

    async Task Because() => _awaiting = (await _grain.GetFuturesAwaiting(_parentPath, new Key(Stored, ArrayIndexers.NoIndexers), null))
        .Select(future => future.Id)
        .ToHashSet();

    void Destroy() => _telemetry.Dispose();

    [Fact] void should_return_the_future_with_the_same_text() => _awaiting.Contains(_sameText.Id).ShouldBeTrue();
    [Fact] void should_not_return_the_future_with_different_text() => _awaiting.Contains(_differentText.Id).ShouldBeFalse();
    [Fact] void should_return_the_future_with_the_same_text_as_a_json_element() => _awaiting.Contains(_materializedText.Id).ShouldBeTrue();

    static ProjectionFuture ForParent(ulong sequence, object key) => Future(sequence, 1) with
    {
        ParentPath = _parentPath,
        ParentKey = new Key(key, ArrayIndexers.NoIndexers)
    };
}
