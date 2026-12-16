// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;

namespace Cratis.Chronicle.Storage.MongoDB.Observation.for_FailedPartitionClassMap.when_round_tripping;

public class with_a_replay_bound : Specification
{
    FailedPartition _bounded;
    FailedPartition _unbounded;
    BsonDocument _unboundedDocument;

    void Establish()
    {
        if (!BsonClassMap.IsClassMapRegistered(typeof(FailedPartition)))
        {
            BsonClassMap.RegisterClassMap<FailedPartition>(new FailedPartitionClassMap().Configure);
        }
    }

    void Because()
    {
        _bounded = BsonSerializer.Deserialize<FailedPartition>(new FailedPartition { Partition = "partition", ReplayUpTo = 50UL }.ToBson());
        var unbounded = new FailedPartition { Partition = "partition" }.ToBson();
        _unboundedDocument = BsonSerializer.Deserialize<BsonDocument>(unbounded);
        _unbounded = BsonSerializer.Deserialize<FailedPartition>(unbounded);
    }

    [Fact] void should_keep_the_bound() => _bounded.ReplayUpTo.ShouldEqual(new Concepts.Events.EventSequenceNumber(50UL));
    [Fact] void should_keep_an_absent_bound_absent() => _unbounded.ReplayUpTo.ShouldBeNull();
    [Fact] void should_not_write_an_absent_bound() => _unboundedDocument.Names.Any(_ => string.Equals(_, nameof(FailedPartition.ReplayUpTo), StringComparison.OrdinalIgnoreCase)).ShouldBeFalse();
}
