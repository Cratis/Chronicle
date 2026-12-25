// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;

namespace Cratis.Chronicle.Storage.MongoDB.Observation.for_FailedPartitionClassMap.when_round_tripping;

public class with_a_retry_start : Specification
{
    readonly FailedPartitionRetryStart _start = new(50UL, Guid.NewGuid());
    FailedPartition _restored;
    FailedPartition _restoredLegacy;
    LegacyFailedPartitionReader _oldReader;

    void Establish() => SpecSerializationSetup.Initialize();

    void Because()
    {
        var failure = new FailedPartition
        {
            ObserverId = "observer",
            Partition = "partition",
            Attempts = [new() { SequenceNumber = 45UL }, new() { SequenceNumber = 53UL }]
        };
        _restoredLegacy = BsonSerializer.Deserialize<FailedPartition>(failure.ToBson());
        failure.RetryStart = _start;
        var updated = failure.ToBson();
        _restored = BsonSerializer.Deserialize<FailedPartition>(updated);
        _oldReader = BsonSerializer.Deserialize<LegacyFailedPartitionReader>(updated);
    }

    [Fact] void should_restore_the_changed_start() => _restored.RetryStart.ShouldEqual(_start);
    [Fact] void should_not_invent_a_token_for_a_legacy_record() => _restoredLegacy.RetryStart.ShouldBeNull();
    [Fact] void should_start_a_legacy_record_at_its_first_retained_failure() => _restoredLegacy.EffectiveRetryStart.ShouldEqual(new EventSequenceNumber(45));
    [Fact] void should_allow_an_old_reader_to_read_the_observer_id() => _oldReader.ObserverId.ShouldEqual(new ObserverId("observer"));
}
