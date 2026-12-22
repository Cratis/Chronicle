// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data.Common;
using Cratis.Chronicle.Concepts.Events;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.UniqueConstraints.for_UniqueConstraintsStorage.when_saving;

[PerFactSpecificationLifecycle]
public class and_the_same_source_wins_an_insert_race : given.a_unique_constraints_storage
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_claim_the_requested_value_whether_the_winner_stays_or_releases(bool releases)
    {
        var race = new RacingClaim(
            () => _storage.Save("owner", _definition, 42UL, "old"),
            releases ? () => _storage.Remove("owner", _definition) : null);
        _interceptors.Add(race);

        await _storage.Save("owner", _definition, 43UL, "new");

        race.Inserted.ShouldBeTrue();
        race.Released.ShouldEqual(releases);
        var old = await _storage.IsAllowed("other", _definition, "old");
        var current = await _storage.IsAllowed("other", _definition, "new");
        new[] { old, current }.ShouldEqual((true, EventSequenceNumber.Unavailable), (false, (EventSequenceNumber)43UL));
    }

    sealed class RacingClaim(Func<Task> insertWinner, Func<Task>? releaseWinner) : DbCommandInterceptor
    {
        public bool Inserted { get; private set; }

        public bool Released { get; private set; }

        public override async ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (!Inserted && eventData.CommandSource == CommandSource.ExecuteSqlRaw)
            {
                // An atomic save has no gap, so interleave the winner just before the statement.
                await InsertWinner();
                await ReleaseWinner();
            }

            return result;
        }

        public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            // In the former two-statement save, the insert ran after the update missed.
            if (!Inserted && eventData.CommandSource == CommandSource.SaveChanges) await InsertWinner();
            return result;
        }

        public override Task CommandFailedAsync(DbCommand command, CommandErrorEventData eventData, CancellationToken cancellationToken = default) =>
            eventData.CommandSource == CommandSource.SaveChanges ? ReleaseWinner() : Task.CompletedTask;

        async Task InsertWinner()
        {
            Inserted = true;
            await insertWinner();
        }

        async Task ReleaseWinner()
        {
            if (releaseWinner is null) return;

            await releaseWinner();
            Released = true;
        }
    }
}
