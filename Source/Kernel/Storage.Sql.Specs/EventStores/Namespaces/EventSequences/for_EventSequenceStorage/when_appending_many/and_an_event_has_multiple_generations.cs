// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Text.Json;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences.for_EventSequenceStorage.when_appending_many;

public class and_an_event_has_multiple_generations : given.an_event_sequence_storage
{
    AppendedEvent _acknowledged;
    EventEntry _stored;
    ExpandoObject _original;

    async Task Because()
    {
        _original = new ExpandoObject();
        ((IDictionary<string, object?>)_original)["legacyValue"] = "original";
        var upcast = new ExpandoObject();
        ((IDictionary<string, object?>)upcast)["value"] = "migrated";
        var @event = new EventToAppendToStorage(EventSequenceNumber.First, EventSourceType.Default, "some-source", EventStreamType.All, EventStreamId.Default, _eventType, CorrelationId.NotSet, [], [], [], DateTimeOffset.UtcNow, new ExpandoObject(), "stale-hash")
        {
            GenerationalContent = new Dictionary<EventTypeGeneration, ExpandoObject> { [EventTypeGeneration.First] = _original, [new EventTypeGeneration(2)] = upcast },
            ContentHashes = new Dictionary<EventTypeGeneration, EventHash> { [EventTypeGeneration.First] = "original-hash", [new EventTypeGeneration(2)] = "migrated-hash" }
        };
        _acknowledged = (await _storage.AppendMany([@event])).GetResult().Single();
        await using var context = CreateContext();
        _stored = context.Events.Single();
    }

    [Fact] void should_store_the_upcast_content() => JsonSerializer.Deserialize<JsonElement>(_stored.Content).GetProperty("2").GetProperty("value").GetString().ShouldEqual("migrated");
    [Fact] void should_store_the_upcast_hash() => JsonSerializer.Deserialize<JsonElement>(_stored.ContentHashes).GetProperty("2").GetString().ShouldEqual("migrated-hash");
    [Fact] void should_acknowledge_both_generations() => _acknowledged.GenerationalContent.Keys.ShouldContainOnly([1, 2]);
    [Fact] void should_acknowledge_the_appended_generations_content() => _acknowledged.Content.ShouldEqual(_original);
    [Fact] void should_acknowledge_the_appended_generations_hash() => _acknowledged.Context.Hash.ShouldEqual((EventHash)"original-hash");
}
