// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.Sql.Sinks;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences.for_EventSequenceStorage.when_reading_back;

[Collection(PostgreSqlCollection.Name)]
public class an_event_with_only_defaults_from_postgresql(PostgreSqlFixture fixture) : given.a_server_storage_with_schedules(fixture.CreateDatabase, fixture.DropDatabase)
{
    EventToAppendToStorage _submitted;
    AppendedEvent _stored;

    void Establish() => _submitted = EventAt(0) with { Subject = null, ContentHashes = new Dictionary<EventTypeGeneration, EventHash> { [EventTypeGeneration.First] = "submitted-hash" } };

    async Task Because()
    {
        (await _storage.AppendMany([_submitted])).IsSuccess.ShouldBeTrue();
        using var cursor = await _storage.ReadBackAppend(EventSequenceNumber.First, EventSequenceNumber.First);
        (await cursor.MoveNext()).ShouldBeTrue();
        _stored = cursor.Current.Single();
    }

    [Fact] void should_keep_the_event_source_type() => _stored.Context.EventSourceType.ShouldEqual(_submitted.EventSourceType);
    [Fact] void should_keep_the_event_stream_type() => _stored.Context.EventStreamType.ShouldEqual(_submitted.EventStreamType);
    [Fact] void should_keep_the_event_stream_id() => _stored.Context.EventStreamId.ShouldEqual(_submitted.EventStreamId);
    [Fact] void should_have_no_tags() => _stored.Context.Tags.ShouldBeEmpty();
    [Fact] void should_use_the_event_source_as_the_subject() => _stored.Context.Subject.Value.ShouldEqual(_submitted.EventSourceId.Value);
    [Fact] void should_keep_the_correlation() => _stored.Context.CorrelationId.ShouldEqual(_submitted.CorrelationId);
    [Fact] void should_keep_the_occurrence_within_a_millisecond() => ((_stored.Context.Occurred - _submitted.Occurred).Duration() <= TimeSpan.FromMilliseconds(1)).ShouldBeTrue();
    [Fact] void should_keep_the_content_hash() => _stored.GenerationalHashes[1].ShouldEqual((EventHash)"submitted-hash");
}
