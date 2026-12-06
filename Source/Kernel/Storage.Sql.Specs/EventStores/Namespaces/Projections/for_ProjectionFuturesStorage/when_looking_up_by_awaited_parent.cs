// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Projections.for_ProjectionFuturesStorage;

public class when_looking_up_by_awaited_parent : given.a_futures_storage
{
    ProjectionFuture _legacy;

    async Task Establish()
    {
        _future = _future with { ParentPath = new("parents"), CanonicalParentKey = "parent" };
        _legacy = _future with { Id = ProjectionFutureId.New(), CanonicalParentKey = null };
        var otherKey = _future with { Id = ProjectionFutureId.New(), ParentKey = "another", CanonicalParentKey = "another" };
        var otherPath = _future with { Id = ProjectionFutureId.New(), ParentPath = new("otherParents") };
        ProjectionFuture[] futures = [
            _future,
            _legacy,
            otherKey,
            otherPath,
            _legacy with { Id = ProjectionFutureId.New(), ParentPath = otherPath.ParentPath },
            _future with { Id = ProjectionFutureId.New(), ProjectionId = "other-projection" },
            _legacy with { Id = ProjectionFutureId.New(), ProjectionId = "other-projection" }
        ];
        foreach (var future in futures)
        {
            await _storage.Save(future.ProjectionId, future);
        }

        await using var context = CreateContext();
        var matchingRow = await context.ProjectionFutures.SingleAsync(row => row.Id == _future.Id.Value.ToString());
        var staleRows = await context.ProjectionFutures.Where(row => row.Id == otherKey.Id.Value.ToString() || row.Id == otherPath.Id.Value.ToString()).ToListAsync();
        foreach (var row in staleRows)
        {
            // Simulate an index hash left over from an old write, or a collision.
            row.ParentKeyHash = matchingRow.ParentKeyHash;
        }
        await context.SaveChangesAsync();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    async Task should_only_return_pending_futures_awaiting_the_parent(bool parkMatch)
    {
        if (parkMatch)
        {
            await _storage.Park(_future.ProjectionId, _future.Id, ParkReason.ChildPathNotFound, DateTimeOffset.UtcNow);
        }

        var found = (await _storage.GetAwaiting(_future.ProjectionId, _future.ParentPath, "parent")).Select(future => future.Id).ToHashSet();
        ProjectionFutureId[] expected = parkMatch ? [_legacy.Id] : [_future.Id, _legacy.Id];
        found.SetEquals(expected).ShouldBeTrue();
    }
}
