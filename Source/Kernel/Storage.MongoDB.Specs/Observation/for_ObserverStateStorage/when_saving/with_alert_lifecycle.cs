// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Observation;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Driver;
using KernelObserverState = Cratis.Chronicle.Storage.Observation.ObserverState;

namespace Cratis.Chronicle.Storage.MongoDB.Observation.for_ObserverStateStorage.when_saving;

public class with_alert_lifecycle : Specification
{
    ObserverStateStorage _storage;
    KernelObserverState _state;
    BsonDocument _set;
    BsonDocument _expected;

    void Establish()
    {
        var database = Substitute.For<IEventStoreNamespaceDatabase>();
        var collection = Substitute.For<IMongoCollection<ObserverState>>();
        database.GetObserverStateCollection().Returns(collection);
        collection.UpdateOneAsync(
            Arg.Any<FilterDefinition<ObserverState>>(),
            Arg.Do<UpdateDefinition<ObserverState>>(update =>
            {
                var registry = BsonSerializer.SerializerRegistry;
                _set = update.Render(new RenderArgs<ObserverState>(registry.GetSerializer<ObserverState>(), registry))["$set"].AsBsonDocument;
            }),
            Arg.Any<UpdateOptions>(),
            Arg.Any<CancellationToken>()).Returns(new UpdateResult.Acknowledged(1, 1, null));
        _storage = new(database);
        _state = new()
        {
            Identifier = "observer",
            AlertLifecycleId = Guid.NewGuid(),
            AlertRevision = 42,
            AlertDisposition = AlertDisposition.Retired,
            QuarantineEpisodeId = Guid.NewGuid(),
            LastConcludedReplayJob = JobId.New()
        };
        _expected = _state.ToMongoDB().ToBsonDocument();
    }

    async Task Because() => (await _storage.Save(_state, Concepts.EventSequences.EventSequenceId.Log, ObserverStateRevision.Unversioned)).Outcome.ShouldEqual(ObserverStateSaveOutcome.Saved);

    [Fact] void should_set_the_lifecycle() => ValueIn(_set, nameof(ObserverState.AlertLifecycleId)).ShouldEqual(ValueIn(_expected, nameof(ObserverState.AlertLifecycleId)));
    [Fact] void should_set_the_revision() => ValueIn(_set, nameof(ObserverState.AlertRevision)).ShouldEqual(ValueIn(_expected, nameof(ObserverState.AlertRevision)));
    [Fact] void should_set_the_disposition() => ValueIn(_set, nameof(ObserverState.AlertDisposition)).ShouldEqual(ValueIn(_expected, nameof(ObserverState.AlertDisposition)));
    [Fact] void should_set_the_quarantine_identity() => ValueIn(_set, nameof(ObserverState.QuarantineEpisodeId)).ShouldEqual(ValueIn(_expected, nameof(ObserverState.QuarantineEpisodeId)));
    [Fact] void should_set_the_concluded_replay_job() => ValueIn(_set, nameof(ObserverState.LastConcludedReplayJob)).ShouldEqual(ValueIn(_expected, nameof(ObserverState.LastConcludedReplayJob)));

    static BsonValue ValueIn(BsonDocument document, string property) => document[BsonClassMap.LookupClassMap(typeof(ObserverState)).GetMemberMap(property).ElementName];
}
