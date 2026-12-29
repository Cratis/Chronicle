// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.MongoDB.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.Jobs;
using MongoDB.Bson;
using MongoDB.Bson.IO;
using MongoDB.Bson.Serialization;

namespace Cratis.Chronicle.Storage.MongoDB.Jobs.for_JobStateSerializer.when_round_tripping;

public class the_end_of_a_replay : Specification
{
    JobStateWithLastHandledEvent _withEnd;
    JobStateWithLastHandledEvent _legacy;

    void Because()
    {
        _withEnd = RoundTrip();
        _legacy = RoundTrip(legacy: true);
    }

    [Fact] void should_keep_the_end() => _withEnd.ReplayEndSequenceNumber.ShouldEqual((EventSequenceNumber)42UL);
    [Fact] void should_read_an_older_state_as_having_no_end() => _legacy.ReplayEndSequenceNumber.ShouldEqual(EventSequenceNumber.Unavailable);

    static JobStateWithLastHandledEvent RoundTrip(bool legacy = false)
    {
        var serializer = new JobStateSerializer(Substitute.For<IJobTypes>());
        var stateType = typeof(JobStateWithLastHandledEvent);
        var state = new JobStateWithLastHandledEvent { Id = JobId.New(), Type = new("replay"), Status = JobStatus.Running, ReplayEndSequenceNumber = 42UL };
        var document = new BsonDocument();
        using (var writer = new BsonDocumentWriter(document))
        {
            serializer.Serialize(BsonSerializationContext.CreateRoot(writer), new BsonSerializationArgs { NominalType = stateType }, state);
        }
        if (legacy)
        {
            var member = BsonClassMap.LookupClassMap(stateType).GetMemberMap(nameof(JobStateWithLastHandledEvent.ReplayEndSequenceNumber));
            document.Remove(member.ElementName);
        }

        var persisted = BsonSerializer.Deserialize<BsonDocument>(document.ToBson());
        using var reader = new BsonDocumentReader(persisted);
        return (JobStateWithLastHandledEvent)serializer.Deserialize(BsonDeserializationContext.CreateRoot(reader), new BsonDeserializationArgs { NominalType = stateType });
    }
}
