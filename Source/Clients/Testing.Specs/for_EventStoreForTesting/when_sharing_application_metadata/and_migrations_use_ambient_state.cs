// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;
using Cratis.Chronicle.Events.Migrations;
using Cratis.Chronicle.Testing.Events;
using Cratis.Chronicle.Testing.for_EventStoreForTesting.given;

namespace Cratis.Chronicle.Testing.for_EventStoreForTesting.when_sharing_application_metadata;

[Collection(nameof(schema_sharing_collection))]
public class and_migrations_use_ambient_state : Specification
{
    static readonly AsyncLocal<string?> _migrationValue = new();
    readonly InMemoryClientArtifactsProvider _artifacts = new()
    {
        EventTypes = [typeof(Recorded), typeof(RecordedV1)],
        EventTypeMigrators = [typeof(RecordedMigration)]
    };

    string _replayedValue;

    async Task Because()
    {
        var previousValue = _migrationValue.Value;
        try
        {
            _migrationValue.Value = "first";
            using var first = new EventStoreForTesting(null, _artifacts);
            _migrationValue.Value = "second";
            using var second = new EventStoreForTesting(null, _artifacts);

            // Replaying must use the recipe fixed when the second store was seeded, not ambient state on read.
            _migrationValue.Value = "replay";
            var source = EventSourceId.New();
            (await second.EventLog.Append(source, new RecordedV1())).IsSuccess.ShouldBeTrue();
            var events = await second.EventLog.GetFromSequenceNumber(EventSequenceNumber.First, source);
            _replayedValue = ((Recorded)events.Single().Content).Value;
        }
        finally
        {
            _migrationValue.Value = previousValue;
        }
    }

    [Fact] void should_replay_with_the_second_stores_migration_value() => _replayedValue.ShouldEqual("second");

    [EventType("testing-catalog-ambient-migration-recorded", generation: 2)]
    public record Recorded(string Value);

    [EventTypeGenerationFor<Recorded>(1)]
    public record RecordedV1;

    public class RecordedMigration : EventTypeMigration<Recorded, RecordedV1>
    {
        public override void Upcast(IEventMigrationBuilder<Recorded, RecordedV1> builder) =>
            builder.Properties(properties => properties.DefaultValue(recorded => recorded.Value, _migrationValue.Value ?? "none"));

        public override void Downcast(IEventMigrationBuilder<RecordedV1, Recorded> builder) =>
            builder.Properties(_ => { });
    }
}
