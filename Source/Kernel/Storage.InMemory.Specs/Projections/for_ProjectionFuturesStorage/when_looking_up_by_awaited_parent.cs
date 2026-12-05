// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Storage.InMemory.Projections.for_ProjectionFuturesStorage;

public class when_looking_up_by_awaited_parent : Specification
{
    readonly ProjectionFuturesStorage _storage = new();
    ProjectionFuture _match;
    ProjectionFuture _legacy;

    async Task Establish()
    {
        _match = new(
            ProjectionFutureId.New(),
            "projection",
            new AppendedEvent(EventContext.Empty, new ExpandoObject()),
            "parents",
            "children",
            "id",
            "id",
            new Key(42, ArrayIndexers.NoIndexers),
            DateTimeOffset.UtcNow)
        {
            CanonicalParentKey = "42"
        };
        _legacy = _match with { Id = ProjectionFutureId.New(), CanonicalParentKey = null };
        ProjectionFuture[] futures = [
            _match,
            _legacy,
            _match with { Id = ProjectionFutureId.New(), ParentKey = new(43, ArrayIndexers.NoIndexers), CanonicalParentKey = "43" },
            _match with { Id = ProjectionFutureId.New(), ParentPath = new("otherParents") },
            _legacy with { Id = ProjectionFutureId.New(), ParentPath = new("otherParents") },
            _match with { Id = ProjectionFutureId.New(), ProjectionId = "other-projection" },
            _legacy with { Id = ProjectionFutureId.New(), ProjectionId = "other-projection" }
        ];
        foreach (var future in futures)
        {
            await _storage.Save(future.ProjectionId, future);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    async Task should_only_return_pending_futures_awaiting_the_parent(bool parkMatch)
    {
        if (parkMatch)
        {
            await _storage.Park(_match.ProjectionId, _match.Id, ParkReason.ChildPathNotFound, DateTimeOffset.UtcNow);
        }

        var found = (await _storage.GetAwaiting(_match.ProjectionId, _match.ParentPath, "42")).Select(future => future.Id).ToHashSet();
        ProjectionFutureId[] expected = parkMatch ? [_legacy.Id] : [_match.Id, _legacy.Id];
        found.SetEquals(expected).ShouldBeTrue();
    }
}
