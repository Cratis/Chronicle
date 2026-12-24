// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Storage.MongoDB.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Projections.for_ProjectionFuturesStorage;

[Collection(MongoDBCollection.Name)]
public class when_looking_up_parked_futures_for_an_event(MongoDBFixture fixture) : given.a_storage_with_a_personal_future(fixture)
{
    static readonly EventSequenceId _anotherSequence = "another-sequence";
    ParkedFutureReference[] _references;
    Concepts.Projections.ProjectionFuture _parkedReference;

    async Task Establish()
    {
        _parkedReference = ReferenceTo(CreateFuture(10)) with { EventSequenceId = _anotherSequence };
        await _storage.Save(_projectionId, _parkedReference);
        await _storage.Save(_projectionId, ReferenceTo(CreateFuture(10)));
        await _storage.Park(_projectionId, _future.Id, ParkReason.ReferenceNotEstablished, _parkedAt);
        await _storage.Park(_projectionId, _parkedReference.Id, ParkReason.RetryFailedAfterAge, _parkedAt);
    }

    async Task Because() => _references = (await _storage.GetParkedIdsForEvent(_projectionId, 10)).ToArray();

    [Fact] void should_return_only_the_parked_futures() => _references.Select(_ => _.Id).ShouldContainOnly(_future.Id, _parkedReference.Id);
    [Fact] void should_return_the_event_sequence_of_a_reference() => Found(_parkedReference.Id).ShouldEqual((_anotherSequence, true));
    [Fact] void should_not_know_the_event_sequence_of_a_future_that_holds_its_content() => Found(_future.Id).ShouldEqual((null, false));

    (EventSequenceId? SequenceId, bool IsReference) Found(ProjectionFutureId id)
    {
        var reference = _references.Single(_ => _.Id == id);
        return (reference.EventSequenceId, reference.IsReference);
    }
}
