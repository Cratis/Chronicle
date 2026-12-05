// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Projections.for_ProjectionFuturesStorage;

public class when_a_previous_release_reads_a_parked_future : given.a_storage_with_two_futures
{
    string[] _ids;
    string[] _content;
    string[] _parentKeys;

    async Task Establish() => await _storage.Park(_future.ProjectionId, _future.Id, ParkReason.RetryFailedAfterAge, _parkedAt);

    async Task Because()
    {
        // The v19.209.0 query: every row of the projection, with no state filter, reading only the columns that release knew.
        await using var context = CreateContext();
        var projection = _future.ProjectionId.Value;
        _ids = await context.Database.SqlQuery<string>($"SELECT \"Id\" AS \"Value\" FROM \"ProjectionFutures\" WHERE \"ProjectionId\" = {projection}").ToArrayAsync();
        _content = await context.Database.SqlQuery<string>($"SELECT \"EventContentJson\" AS \"Value\" FROM \"ProjectionFutures\" WHERE \"Id\" = {_future.Id.Value.ToString()}").ToArrayAsync();
        _parentKeys = await context.Database.SqlQuery<string>($"SELECT \"ParentKeyJson\" AS \"Value\" FROM \"ProjectionFutures\" WHERE \"Id\" = {_future.Id.Value.ToString()}").ToArrayAsync();
    }

    [Fact] void should_return_the_parked_row() => _ids.ShouldContain(_future.Id.Value.ToString());
    [Fact] void should_return_the_content() => _content.Single().ShouldContain("payload-of-the-first");
    [Fact] void should_return_the_parent_key() => _parentKeys.Single().ShouldContain("parent");
}
