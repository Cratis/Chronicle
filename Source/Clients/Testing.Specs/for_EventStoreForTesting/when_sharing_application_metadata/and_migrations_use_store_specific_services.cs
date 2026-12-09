// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;
using Cratis.Chronicle.Events.Migrations;
using Cratis.Chronicle.Testing.Events;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Chronicle.Testing.for_EventStoreForTesting.when_sharing_application_metadata;

public class and_migrations_use_store_specific_services : Specification
{
    [Fact]
    async Task should_use_each_stores_migration()
    {
        var artifacts = new InMemoryClientArtifactsProvider
        {
            EventTypes = [typeof(Recorded), typeof(RecordedV1)],
            EventTypeMigrators = [typeof(RecordedMigration)]
        };
        var migrated = await Task.WhenAll(AppendAndRead(artifacts, "first"), AppendAndRead(artifacts, "second"));
        migrated.ShouldEqual(["first", "second"]);
    }

    static async Task<string> AppendAndRead(InMemoryClientArtifactsProvider artifacts, string value)
    {
        await using var services = new ServiceCollection().AddSingleton(new MigrationDefault(value)).BuildServiceProvider();
        using var store = new EventStoreForTesting(services, artifacts);
        var source = EventSourceId.New();
        (await store.EventLog.Append(source, new RecordedV1())).IsSuccess.ShouldBeTrue();
        var events = await store.EventLog.GetFromSequenceNumber(EventSequenceNumber.First, source);
        return ((Recorded)events.Single().Content).Value;
    }

    public record MigrationDefault(string Value)
    {
        public MigrationDefault() : this("none")
        {
        }
    }

    [EventType("testing-catalog-service-migration-recorded", generation: 2)]
    public record Recorded(string Value);

    [EventTypeGenerationFor<Recorded>(1)]
    public record RecordedV1;

    public class RecordedMigration(MigrationDefault? service = null) : EventTypeMigration<Recorded, RecordedV1>
    {
        public override void Upcast(IEventMigrationBuilder<Recorded, RecordedV1> builder) =>
            builder.Properties(properties => properties.DefaultValue(recorded => recorded.Value, service?.Value ?? "none"));

        public override void Downcast(IEventMigrationBuilder<RecordedV1, Recorded> builder) =>
            builder.Properties(_ => { });
    }
}
