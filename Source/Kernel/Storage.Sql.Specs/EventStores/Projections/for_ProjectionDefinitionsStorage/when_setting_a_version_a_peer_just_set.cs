// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data.Common;
using Cratis.Arc.EntityFrameworkCore.Concepts;
using Cratis.Chronicle.Concepts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Projections.for_ProjectionDefinitionsStorage;

public class when_setting_a_version_a_peer_just_set : given.a_populated_definition
{
    PeerWritesTheSameVersionFirst _peer;
    ProjectionDefinitionsStorage _racingStorage;
    bool _result;

    async Task Establish()
    {
        await _storage.Save(_definition);
        string connectionString;
        await using (var scope = await _database.EventStore("projections-store"))
        {
            connectionString = scope.DbContext.Database.GetConnectionString()!;
        }

        _peer = new();
        var database = Substitute.For<IDatabase>();
        database.EventStore(Arg.Any<EventStoreName>()).Returns(_ =>
        {
            var options = new DbContextOptionsBuilder<EventStoreDbContext>()
                .UseSqlite(connectionString).AddConceptAsSupport().WithoutServiceProviderCaching()
                .AddInterceptors(_peer).Options;
            return Task.FromResult(new DbContextScope<EventStoreDbContext>(new EventStoreDbContext(options), () => { }));
        });
        _racingStorage = new("projections-store", database);
    }

    async Task Because() => _result = await _racingStorage.TrySetVersion(_definition.Identifier, null, "1.0.0");

    [Fact] void should_have_raced_the_peer() => _peer.Wrote.ShouldBeTrue();
    [Fact] void should_report_the_version_as_set() => _result.ShouldBeTrue();
    [Fact] async Task should_store_the_version() => (await _storage.Get(_definition.Identifier)).Version.ShouldEqual("1.0.0");

    /// <summary>
    /// Just before the guarded update runs, changes the row to exactly the payload this call is about to write, as a peer would have.
    /// </summary>
    sealed class PeerWritesTheSameVersionFirst : DbCommandInterceptor
    {
        public bool Wrote { get; private set; }

        public override async ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (!Wrote && command.CommandText.StartsWith("UPDATE", StringComparison.Ordinal))
            {
                Wrote = true;
                await using var peer = command.Connection!.CreateCommand();
                peer.Transaction = command.Transaction;
                peer.CommandText = """UPDATE "Projections" SET "Definitions" = $payload WHERE "Id" = $id""";
                peer.Parameters.Add(Parameter(peer, "$payload", command.Parameters[0].Value));
                peer.Parameters.Add(Parameter(peer, "$id", command.Parameters[1].Value));
                await peer.ExecuteNonQueryAsync(cancellationToken);
            }

            return result;
        }

        static DbParameter Parameter(DbCommand command, string name, object? value)
        {
            var parameter = command.CreateParameter();
            parameter.ParameterName = name;
            parameter.Value = value;
            return parameter;
        }
    }
}
