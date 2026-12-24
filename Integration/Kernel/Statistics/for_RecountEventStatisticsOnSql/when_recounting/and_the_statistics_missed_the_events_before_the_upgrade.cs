// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Connections;
using Cratis.Chronicle.Contracts;
using Cratis.Chronicle.EventStores;
using Cratis.Chronicle.Jobs;
using Cratis.Chronicle.Patches;
using Cratis.Chronicle.Registrations;
using Cratis.Chronicle.Setup;
using Cratis.Chronicle.Statistics;
using Microsoft.Extensions.Options;
using Npgsql;
using Orleans.Storage;
using Testcontainers.PostgreSql;
using context = Cratis.Chronicle.Kernel.Integration.Statistics.for_RecountEventStatisticsOnSql.when_recounting.and_the_statistics_missed_the_events_before_the_upgrade.context;
using CustomerNamed = Cratis.Chronicle.Kernel.Integration.EventSequences.for_EventSequence.given.CustomerNamed;
using KernelChronicleBuilder = Cratis.Chronicle.Configuration.IChronicleBuilder;
using KernelEventSequenceId = Cratis.Chronicle.Concepts.EventSequences.EventSequenceId;
using KernelObserverKey = Cratis.Chronicle.Concepts.Observation.ObserverKey;
using SignalingObserverStorage = Cratis.Chronicle.Kernel.Integration.EventSequences.for_EventSequence.given.PatternCaptureFixture.SignalingObserverStorage;

namespace Cratis.Chronicle.Kernel.Integration.Statistics.for_RecountEventStatisticsOnSql.when_recounting;

[Collection(for_StatisticsReader.given.StatisticsCollection.Name)]
public class and_the_statistics_missed_the_events_before_the_upgrade(context context) : Given<context>(context)
{
    public class context(for_StatisticsReader.given.StatisticsFixture fixture) : Specification<for_StatisticsReader.given.StatisticsFixture>(fixture)
    {
        const string Tenant = "tenant";

        // Disposed asynchronously in Destroy.
#pragma warning disable CA2213
        readonly PostgreSqlContainer _database = new PostgreSqlBuilder("postgres:16")
            .WithPassword(Guid.NewGuid().ToString("N"))
            .Build();
#pragma warning restore CA2213

        string _storeName = string.Empty;
        IEventStore _store = default!;
        IStatisticsReader _statistics = default!;
        Configuration.ChronicleOptions _options = default!;
        KernelObserverKey _observerKey = default!;

        public long CountAfterTheFix;
        public int RowsRemoved;
        public long CountWithTheCheckpointAhead;
        public long CountAfterTheRecount;

        /// <summary>
        /// Gets the observer storage, which the silo's services own and dispose.
        /// </summary>
        SignalingObserverStorage ObserverStorage => (SignalingObserverStorage)Services.GetRequiredKeyedService<IGrainStorage>(WellKnownGrainStorageProviders.ObserverState);

        public override bool AutoDiscoverArtifacts => false;
        public override IEnumerable<Type> EventTypes => [typeof(CustomerNamed)];

        protected override Action<KernelChronicleBuilder> GetStorageConfigurator(string mongoServer)
        {
            // The kernel reads the storage type from the options to choose the sink of its own projections, so they carry the database too.
            _database.StartAsync().GetAwaiter().GetResult();
            _options = new() { Storage = new Configuration.Storage { Type = "PostgreSql", ConnectionDetails = _database.GetConnectionString() } };
            return builder =>
            {
                builder.WithSql(_options);
                builder.SiloBuilder.ConfigureServices(services =>
                {
                    services.AddSingleton(Options.Create(_options));
                    services.AddKeyedSingleton<IGrainStorage>(WellKnownGrainStorageProviders.ObserverState, (provider, _) =>
                        ActivatorUtilities.CreateInstance<SignalingObserverStorage>(provider));
                });
            };
        }

        async Task Establish()
        {
            // Short, because PostgreSQL truncates long database names, which are built from the store and namespace names.
            _storeName = $"rc{Guid.NewGuid():N}"[..10];
            var services = (IChronicleServicesAccessor)Services.GetRequiredService<IChronicleConnection>();
            _statistics = new StatisticsReader(services.Services.ReadModels, Services.GetRequiredService<IGrainFactory>(), Services.GetRequiredService<IEventStoreInitialization>());
            _observerKey = new KernelObserverKey("$system.statistics.event-types", _storeName, Tenant, KernelEventSequenceId.Log);
            _store = await ChronicleClient.GetEventStore(_storeName, Tenant);
            await _store.DiscoverAll();
            await _store.RegisterAll();
            (await _store.WaitForRegistration(TimeSpan.FromSeconds(30))).IsSuccess.ShouldBeTrue();
            await Append(3);
            CountAfterTheFix = await ReadCount();

            // What an upgraded store looks like: the observer is past these events and the rows never held their count.
            RowsRemoved = await RemoveTheStatisticsRows();
            CountWithTheCheckpointAhead = await ReadCount();
        }

        async Task Because()
        {
            var patch = ActivatorUtilities.CreateInstance<RecountEventStatisticsOnSql>(Services);
            await patch.Up();

            // Appended while the recount runs: counted once, whether before or after the swap.
            await Append(2);
            await _store.Jobs.WaitForJobsToDrainSuccessfully(TimeSpan.FromSeconds(60));
            CountAfterTheRecount = await ReadCount();
        }

        async Task Destroy() => await _database.DisposeAsync();

        async Task Append(int count)
        {
            for (var index = 0; index < count; index++)
            {
                var append = await _store.EventLog.Append("customer", new CustomerNamed($"Customer {index}"));
                append.IsSuccess.ShouldBeTrue();
                await ObserverStorage.WaitForHandled(_observerKey, append.SequenceNumber.Value);
            }
        }

        async Task<long> ReadCount()
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            return (await _statistics.GetEventTypeStatistics(_storeName, Tenant, timeout.Token)).Sum(row => (long)row.Count);
        }

        async Task<int> RemoveTheStatisticsRows()
        {
            var removed = 0;
            await using var server = new NpgsqlConnection(_database.GetConnectionString());
            await server.OpenAsync();
            var databases = new List<string>();
            await using (var list = new NpgsqlCommand("SELECT datname FROM pg_database WHERE NOT datistemplate", server))
            await using (var reader = await list.ExecuteReaderAsync())
            {
                while (await reader.ReadAsync())
                {
                    databases.Add(reader.GetString(0));
                }
            }

            foreach (var database in databases.Where(name => name.Contains(_storeName, StringComparison.OrdinalIgnoreCase)))
            {
                var connectionString = new NpgsqlConnectionStringBuilder(_database.GetConnectionString()) { Database = database }.ConnectionString;
                await using var connection = new NpgsqlConnection(connectionString);
                await connection.OpenAsync();
                var tables = new List<string>();
                await using (var find = new NpgsqlCommand("SELECT table_name FROM information_schema.tables WHERE table_name ILIKE '%EventTypeStatistics%'", connection))
                await using (var reader = await find.ExecuteReaderAsync())
                {
                    while (await reader.ReadAsync())
                    {
                        tables.Add(reader.GetString(0));
                    }
                }

                foreach (var table in tables)
                {
                    // The name comes from the catalog and is quoted, so no input reaches the statement.
#pragma warning disable CA2100
                    await using var delete = new NpgsqlCommand($"DELETE FROM {new NpgsqlCommandBuilder().QuoteIdentifier(table)}", connection);
#pragma warning restore CA2100
                    removed += await delete.ExecuteNonQueryAsync();
                }
            }

            return removed;
        }
    }

    [Fact] void should_count_the_events_from_the_upgrade_onward_once_the_fix_is_in() => Context.CountAfterTheFix.ShouldEqual(3);
    [Fact] void should_start_from_statistics_that_miss_the_earlier_events() => Context.CountWithTheCheckpointAhead.ShouldEqual(0);
    [Fact] void should_have_found_the_statistics_rows_to_remove() => Context.RowsRemoved.ShouldBeGreaterThan(0);
    [Fact] void should_count_every_event_exactly_once_after_the_recount() => Context.CountAfterTheRecount.ShouldEqual(5);
}
