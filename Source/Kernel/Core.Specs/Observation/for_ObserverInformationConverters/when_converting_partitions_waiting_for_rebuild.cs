// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_ObserverInformationConverters;

public class when_converting_partitions_waiting_for_rebuild : Specification
{
    static readonly DateTimeOffset _end = new(2026, 1, 1, 0, 5, 0, TimeSpan.Zero);
    ObserverInformation _result;

    void Because()
    {
        var waits = Enumerable.Range(0, ObserverInformationConverters.MaxListedPartitions + 1)
            .Reverse()
            .Select(_ => ReplayClaim($"partition-{_:D3}") with { WaitsUntil = _end })
            .ToArray();
        _result = ObserverInformationConverters.ToObserverInformation(new(), new ObserverState
        {
            ReplayingPartitions = waits.Select(_ => _.Partition).Append((Key)"no-end").ToHashSet(),
            PartitionClaims = [.. waits, ReplayClaim("no-end"), ReplayClaim("not-held") with { WaitsUntil = _end }]
        });
    }

    [Fact] void should_list_only_held_partitions_with_a_wait_in_key_order_up_to_the_limit() =>
        _result.PartitionsWaitingForRebuild.Select(_ => _.Partition).ShouldEqual(
            Enumerable.Range(0, ObserverInformationConverters.MaxListedPartitions).Select(_ => $"partition-{_:D3}"));

    [Fact] void should_report_the_stored_end() => _result.PartitionsWaitingForRebuild.All(_ => _.Until == _end).ShouldBeTrue();

    static PartitionClaim ReplayClaim(string key) => new(key, ClaimHolderKind.PartitionReplay, null, new(1), 0UL, []);
}
