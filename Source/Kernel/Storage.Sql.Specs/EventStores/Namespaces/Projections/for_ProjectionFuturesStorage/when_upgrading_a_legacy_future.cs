// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Projections;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Projections.for_ProjectionFuturesStorage;

public class when_upgrading_a_legacy_future : given.a_futures_storage
{
    ProjectionFuture _read;
    int _pending;
    int _parked;
    ProjectionFuture _awaiting;

    async Task Establish()
    {
        await using var context = CreateContext();
        await context.Database.ExecuteSqlRawAsync("DROP TABLE \"ProjectionFutures\"");
        var original = new Migrations.v15_0_0 { ActiveProvider = context.Database.ProviderName! };
        foreach (var command in context.GetService<IMigrationsSqlGenerator>().Generate(original.UpOperations))
        {
            await context.Database.ExecuteSqlRawAsync(command.CommandText);
        }
        await context.Database.ExecuteSqlRawAsync(context.GetService<IHistoryRepository>().GetDeleteScript("NS-ProjectionFutures-v19_37_8"));
        await context.Database.ExecuteSqlRawAsync(context.GetService<IHistoryRepository>().GetDeleteScript("NS-ProjectionFutures-v19_208_4"));
        await context.Database.ExecuteSqlRawAsync(context.GetService<IHistoryRepository>().GetDeleteScript("NS-ProjectionFutures-v19_210_1"));
        await context.Database.ExecuteSqlRawAsync(context.GetService<IHistoryRepository>().GetDeleteScript("NS-v20_1_7"));
        await context.Database.ExecuteSqlAsync($$"""
            INSERT INTO "ProjectionFutures"
                ("Id", "ProjectionId", "EventSequenceNumber", "EventTypeId", "EventTypeGeneration", "EventSourceId",
                 "EventContentJson", "ParentPath", "ChildPath", "IdentifiedByProperty", "ParentIdentifiedByProperty", "ParentKeyJson", "Created")
            VALUES ({{_future.Id.Value.ToString()}}, 'projection', 42, 'ChildCreated', 3, 'child-42',
                    '{}', '', 'children', 'id', 'parentId', '"parent"', {{DateTimeOffset.Parse("2026-05-12T14:00:00Z")}})
            """);
    }

    async Task Because()
    {
        await using (var context = CreateContext())
        {
            await context.Database.MigrateAsync();
        }
        var pending = (await _storage.GetForProjection(_future.ProjectionId)).ToArray();
        _read = pending.Single();
        _pending = pending.Length;
        _parked = await _storage.CountParked(_future.ProjectionId);
        _awaiting = (await _storage.GetAwaiting(_future.ProjectionId, _future.ParentPath, "parent")).Single();
    }

    [Fact] void should_read_a_legacy_future_as_pending() => _pending.ShouldEqual(1);
    [Fact] void should_not_read_a_legacy_future_as_parked() => _parked.ShouldEqual(0);
    [Fact] void should_find_the_legacy_future_when_looking_up_its_parent() => _awaiting.Id.ShouldEqual(_future.Id);
    [Fact] void should_leave_a_legacy_future_on_the_fallback_path() => _read.CanonicalParentKey.ShouldBeNull();
    [Fact] void should_restore_the_legacy_context() => _read.Event.Context.ShouldEqual(EventContext.Empty with
    {
        SequenceNumber = 42,
        EventType = new EventType("ChildCreated", 3),
        EventSourceId = "child-42"
    });
}
