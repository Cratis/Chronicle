// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.EventSequences.Concurrency;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.EventTypes;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.EventTypes;
using Cratis.Chronicle.Storage.ScheduledAppends;
using Cratis.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Orleans.TestKit;

namespace Cratis.Chronicle.ScheduledAppends.for_ScheduledAppends.given;

public class a_scheduled_appends_grain : Specification
{
    protected const string EventSequenceId = "event-log";
    protected const string Key = "trial:vessel-1";
    protected readonly DateTimeOffset _now = DateTimeOffset.UnixEpoch.AddDays(100);
    protected readonly TestKitSilo _silo = new();
    protected readonly Identity _causedBy = new("subject", "Alice");
    protected readonly CorrelationId _correlationId = CorrelationId.New();
    protected readonly EventType _eventType = new("trial-expired", 1);
    protected Storage.InMemory.ScheduledAppends.ScheduledAppendsStorage _schedules;
    protected IEventSequence _sequence;
    protected IEventTypesStorage _eventTypes;
    protected ScheduledAppends _grain;
    protected Clock _clock;
    protected JsonSchema _schema = JsonSchema.FromJson("""{"type":"object","properties":{"endsAt":{"type":"string"}},"required":["endsAt"]}""");

    /// <summary>
    /// Gets the namespace storage provided to the grain.
    /// </summary>
    protected virtual IScheduledAppendsStorage SchedulesStorage => _schedules;

    protected EventToAppend Event(string endsAt = "2026-12-15T10:00:00Z") => new(
        "Unspecified",
        "vessel-1",
        "Default",
        "Default",
        _eventType,
        [],
        new JsonObject { ["endsAt"] = endsAt });

    protected Task<ScheduleAppendResult> Schedule(DateTimeOffset due, EventToAppend? @event = default, string key = Key) =>
        _grain.Schedule(EventSequenceId, key, due, @event ?? Event(), [], _causedBy, _correlationId);

    protected Task NeverAppended() => _sequence.DidNotReceive().AppendWithIdempotencyKey(Arg.Any<EventToAppend>(), Arg.Any<IdempotencyKey>(), Arg.Any<CorrelationId>(), Arg.Any<IEnumerable<Causation>>(), Arg.Any<Identity>(), Arg.Any<ConcurrencyScope>());

    protected Task<IEnumerable<ScheduledAppend>> Pending() => _schedules.GetMany(EventSequenceId, null, null, 100);

    protected IdempotentAppendResult Appended(ulong sequenceNumber = 42) => new(AppendResult.Success(_correlationId, sequenceNumber));

    async Task Establish()
    {
        _schedules = new();
        _clock = new() { Now = _now };
        _sequence = Substitute.For<IEventSequence>();
        _sequence
            .AppendWithIdempotencyKey(Arg.Any<EventToAppend>(), Arg.Any<IdempotencyKey>(), Arg.Any<CorrelationId>(), Arg.Any<IEnumerable<Causation>>(), Arg.Any<Identity>(), Arg.Any<ConcurrencyScope>())
            .Returns(_ => Appended());
        _silo.AddProbe<IEventSequence>(_ => _sequence);

        _eventTypes = Substitute.For<IEventTypesStorage>();
        _eventTypes.HasFor(_eventType.Id, _eventType.Generation).Returns(true);
        _eventTypes.GetFor(_eventType.Id, _eventType.Generation).Returns(_ => new EventTypeSchema(_eventType, EventTypeOwner.Client, EventTypeSource.Code, _schema));

        var namespaceStorage = Substitute.For<IEventStoreNamespaceStorage>();
        namespaceStorage.ScheduledAppends.Returns(SchedulesStorage);
        var eventStore = Substitute.For<IEventStoreStorage>();
        eventStore.EventTypes.Returns(_eventTypes);
        eventStore.GetNamespace(new("namespace")).Returns(namespaceStorage);
        var storage = Substitute.For<IStorage>();
        storage.GetEventStore(new("store")).Returns(eventStore);

        _silo.AddService(storage);
        _silo.AddService<IEventTypeSchemaCache>(new OwnGenerationSchemaCache());
        _silo.AddService(new JsonSerializerOptions { Converters = { new EnumerableConceptAsJsonConverterFactory(), new ConceptAsJsonConverterFactory() } });
        _silo.AddService<IOptions<ChronicleOptions>>(Options.Create(new ChronicleOptions()));
        _silo.AddService<TimeProvider>(_clock);
        _silo.AddService(Substitute.For<ILogger<ScheduledAppendsDelivery>>());
        _grain = await _silo.CreateGrainAsync<ScheduledAppends>(JsonSerializer.Serialize(new ScheduledAppendsKey("store", "namespace")));
    }

    protected class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; }
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
