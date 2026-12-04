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
    ProjectionFutureId[] _found;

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

    async Task Because() => _found = (await _storage.GetAwaiting(_match.ProjectionId, _match.ParentPath, "42")).Select(future => future.Id).ToArray();

    [Fact] void should_only_find_the_matching_and_legacy_futures() => _found.ToHashSet().SetEquals([_match.Id, _legacy.Id]).ShouldBeTrue();
}
