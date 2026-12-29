// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.FailedPartitions.for_FailedPartitionConverters;

public class when_round_tripping_a_retry_start : Specification
{
    readonly FailedPartitionRetryStart _start = new(50UL, Guid.NewGuid());
    Concepts.Observation.FailedPartition _restoredLegacy;
    Concepts.Observation.FailedPartition _restored;
    LegacyFailedPartitionReader _oldReader;

    void Because()
    {
        var failure = new Concepts.Observation.FailedPartition
        {
            ObserverId = "observer",
            Partition = "partition",
            Attempts = [new() { SequenceNumber = 45UL }, new() { SequenceNumber = 53UL }]
        };
        _restoredLegacy = failure.ToEntity().ToFailedPartition();
        failure.RetryStart = _start;
        var updated = failure.ToEntity();
        _restored = updated.ToFailedPartition();
        _oldReader = JsonSerializer.Deserialize<LegacyFailedPartitionReader>(updated.StateJson)!;
    }

    [Fact] void should_restore_the_changed_start() => _restored.RetryStart.ShouldEqual(_start);
    [Fact] void should_not_invent_a_token_for_a_legacy_record() => _restoredLegacy.RetryStart.ShouldBeNull();
    [Fact] void should_start_a_legacy_record_at_its_first_retained_failure() => _restoredLegacy.EffectiveRetryStart.ShouldEqual(new EventSequenceNumber(45));
    [Fact] void should_allow_an_old_reader_to_read_the_observer_id() => _oldReader.ObserverId.ShouldEqual(new ObserverId("observer"));
}
