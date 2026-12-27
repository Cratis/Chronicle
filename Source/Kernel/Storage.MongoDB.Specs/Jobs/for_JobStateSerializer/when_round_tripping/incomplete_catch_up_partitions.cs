// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Choreography.Storage.MongoDB.Jobs;
using Cratis.Chronicle.Observation.Jobs;
using MongoDB.Bson;
using MongoDB.Bson.IO;
using MongoDB.Bson.Serialization;

namespace Cratis.Chronicle.Storage.MongoDB.Jobs.for_JobStateSerializer.when_round_tripping;

public class incomplete_catch_up_partitions : Specification
{
    readonly IncompletePartition _partition = new("some-partition", 42UL, 10UL);
    JobStateWithLastHandledEvent _withPartition;
    JobStateWithLastHandledEvent _empty;
    JobStateWithLastHandledEvent _legacy;

    void Because()
    {
        _withPartition = RoundTrip([_partition]);
        _empty = RoundTrip([]);
        _legacy = RoundTrip([], legacy: true);
    }

    [Fact] void should_keep_the_incomplete_partition() => _withPartition.IncompletePartitions.ShouldEqual(new[] { _partition });
    [Fact] void should_keep_the_empty_list() => _empty.IncompletePartitions.ShouldBeEmpty();
    [Fact] void should_distinguish_an_older_state_without_the_list() => _legacy.IncompletePartitions.ShouldBeNull();

    static JobStateWithLastHandledEvent RoundTrip(IList<IncompletePartition> partitions, bool legacy = false)
    {
        var serializer = new JobStateSerializer(Substitute.For<IJobTypes>());
        var stateType = typeof(JobStateWithLastHandledEvent);
        var state = new JobStateWithLastHandledEvent { Id = JobId.New(), Type = new("catch-up"), Status = JobStatus.Running, IncompletePartitions = partitions };
        var document = new BsonDocument();
        using (var writer = new BsonDocumentWriter(document))
        {
            serializer.Serialize(BsonSerializationContext.CreateRoot(writer), new BsonSerializationArgs { NominalType = stateType }, state);
        }
        if (legacy)
        {
            var member = BsonClassMap.LookupClassMap(stateType).GetMemberMap(nameof(JobStateWithLastHandledEvent.IncompletePartitions));
            document.Remove(member.ElementName);
        }

        var persisted = BsonSerializer.Deserialize<BsonDocument>(document.ToBson());
        using var reader = new BsonDocumentReader(persisted);
        return (JobStateWithLastHandledEvent)serializer.Deserialize(BsonDeserializationContext.CreateRoot(reader), new BsonDeserializationArgs { NominalType = stateType });
    }
}
