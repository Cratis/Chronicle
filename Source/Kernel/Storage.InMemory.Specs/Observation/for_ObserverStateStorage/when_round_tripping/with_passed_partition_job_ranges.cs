// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Storage.InMemory.Observation.for_ObserverStateStorage.when_round_tripping;

public class with_passed_partition_job_ranges : Specification
{
    readonly ObserverStateStorage _storage = new();
    readonly PassedPartitionJobRange[] _ranges = [new("partition", 12UL, 15UL), new(null, 1UL, 10UL)];
    ObserverState _restored;

    async Task Because()
    {
        var state = ObserverState.Empty with { Identifier = "observer", PassedByPartitionJobs = _ranges };
        await _storage.Save(state, EventSequenceId.Log, ObserverStateRevision.Absent);
        _restored = await _storage.Get(state.Identifier);
    }

    [Fact] void should_restore_both_partition_specific_and_merged_ranges() => _restored.PassedByPartitionJobs!.ShouldContainOnly(_ranges);

    void Destroy() => _storage.Dispose();
}
