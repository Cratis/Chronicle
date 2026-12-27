// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Storage.InMemory.Observation.for_ObserverStateStorage.when_round_tripping;

public class with_partition_claims : Specification
{
    ObserverStateStorage _storage;
    ObserverState _state;
    ObserverState _result;
    ObserverState _legacy;

    void Establish()
    {
        _storage = new();
        _state = ObserverState.Empty with
        {
            Identifier = "observer",
            PartitionClaims =
            [
                new("partition", ClaimHolderKind.PartitionCatchUp, new(Guid.NewGuid()), new(3), 42, []),
                new("other", ClaimHolderKind.PartitionReplay, null, new(6), 47, []) { WaitsUntil = new(2026, 1, 1, 0, 5, 0, TimeSpan.Zero) }
            ],
            ObserverWideClaim = new(ClaimHolderKind.ObserverCatchUp, new(Guid.NewGuid()), new(7), 50, []),
            OwnershipRevision = new(7)
        };
    }

    async Task Because()
    {
        (await _storage.Save(_state, Concepts.EventSequences.EventSequenceId.Log, ObserverStateRevision.Absent)).Outcome.ShouldEqual(ObserverStateSaveOutcome.Saved);
        _result = await _storage.Get(_state.Identifier);
        (await _storage.Save(ObserverState.Empty with { Identifier = "legacy" }, Concepts.EventSequences.EventSequenceId.Log, ObserverStateRevision.Absent)).Outcome.ShouldEqual(ObserverStateSaveOutcome.Saved);
        _legacy = await _storage.Get(new ObserverId("legacy"));
    }

    [Fact] void should_keep_waits_and_claims_without_waits() => _result.PartitionClaims.Select(_ => _.WaitsUntil).ShouldEqual(_state.PartitionClaims.Select(_ => _.WaitsUntil));
    [Fact] void should_keep_partition_claims() => _result.PartitionClaims.ShouldEqual(_state.PartitionClaims);
    [Fact] void should_keep_the_observer_wide_claim() => _result.ObserverWideClaim.ShouldEqual(_state.ObserverWideClaim);
    [Fact] void should_keep_the_revision() => _result.OwnershipRevision.ShouldEqual(_state.OwnershipRevision);
    [Fact] void should_keep_legacy_claims_null() => _legacy.PartitionClaims.ShouldBeNull();
    [Fact] void should_keep_legacy_wide_claim_null() => _legacy.ObserverWideClaim.ShouldBeNull();
    [Fact] void should_keep_legacy_revision_null() => _legacy.OwnershipRevision.ShouldBeNull();

    void Destroy() => _storage.Dispose();
}
