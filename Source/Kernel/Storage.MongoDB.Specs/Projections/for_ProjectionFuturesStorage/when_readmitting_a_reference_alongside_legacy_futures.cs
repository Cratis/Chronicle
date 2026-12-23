// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage.MongoDB.Sinks;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Projections.for_ProjectionFuturesStorage;

[Collection(MongoDBCollection.Name)]
public class when_readmitting_a_reference_alongside_legacy_futures(MongoDBFixture fixture) : given.a_storage_with_two_futures(fixture)
{
    const string Sentinel = "fictional-protected-routing-value";
    static readonly EventSequenceId _eventSequenceId = new("fictional-inbox");
    Concepts.Projections.ProjectionFuture _reference;
    Concepts.Projections.ProjectionFuture[] _pending;
    BsonDocument _raw;

    async Task Establish()
    {
        var original = CreateFuture(30);
        _reference = original with
        {
            IsReference = true,
            EventSequenceId = _eventSequenceId,
            Event = original.Event with { Context = original.Event.Context with { Subject = Sentinel } },
            ParentKey = new Key(Sentinel, ArrayIndexers.NoIndexers),
            CanonicalParentKey = Sentinel
        };
        await _storage.Save(_projectionId, _reference);
        await _storage.Park(_projectionId, _reference.Id, ParkReason.RetryFailedAfterAge, _parkedAt);
    }

    async Task Because()
    {
        await _storage.Readmit(_projectionId, [_reference.Id], _parkedAt);
        _pending = (await CreateStorage().GetForProjection(_projectionId)).ToArray();
        _raw = (await Documents.Find(new BsonDocument("projectionId", _projectionId.Value)).ToListAsync())
            .Single(document => BsonSerializer.Deserialize<ProjectionFuture>(document).Id == _reference.Id);
    }

    [Fact] void should_not_persist_protected_routing_or_subject_values() => _raw.ToJson().ShouldNotContain(Sentinel);
    [Fact] void should_not_persist_event_content() => _raw.ToJson().ShouldNotContain("payload-30");
    [Fact] void should_restore_the_pending_reference() => _pending.Single(future => future.Id == _reference.Id).IsReference.ShouldBeTrue();
    [Fact] void should_restore_the_event_sequence_of_the_reference() => _pending.Single(future => future.Id == _reference.Id).EventSequenceId.ShouldEqual(_eventSequenceId);
    [Fact] void should_still_read_the_legacy_payload() => NameOf(_pending.Single(future => future.Id == _first.Id)).ShouldEqual("payload-10");
}
