// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.Sinks;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Projections.for_ProjectionDefinitionHistoryStorage;

[Collection(PostgreSqlCollection.Name)]
public class when_repeating_a_postgresql_registration(PostgreSqlFixture fixture) : given.a_postgresql_history_storage(fixture)
{
    ProjectionDefinitionHistoryRow _stored;

    async Task Establish() =>
        await _storage.Record(_entry with { RecordedAt = _entry.RecordedAt.ToOffset(TimeSpan.FromHours(2)) });

    async Task Because()
    {
        await _storage.Record(_entry with
        {
            RecordedAt = _entry.RecordedAt.AddDays(1),
            RegisteringVersion = "2.0.0",
            Definition = _entry.Definition with { IsActive = false }
        });

        await using var scope = await Database.EventStore(Store);
        _stored = await scope.DbContext.ProjectionDefinitionHistory.AsNoTracking().SingleAsync();
    }

    [Fact] void should_keep_the_first_instant_in_utc() => _stored.RecordedAt.EqualsExact(_entry.RecordedAt).ShouldBeTrue();
    [Fact] void should_keep_the_first_version() => _stored.RegisteringVersion.ShouldEqual(_entry.RegisteringVersion);
    [Fact] void should_round_trip_the_first_definition_through_ef() => _stored.Definitions.Single().ShouldEqual(_entry.Definition.ToSql().Definitions.Single());
}
