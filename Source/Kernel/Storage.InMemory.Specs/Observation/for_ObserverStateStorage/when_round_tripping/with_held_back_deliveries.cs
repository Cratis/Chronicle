// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Storage.InMemory.Observation.for_ObserverStateStorage.when_round_tripping;

public class with_held_back_deliveries : Specification
{
    ObserverStateStorage _storage;
    ObserverState _legacy;
    ObserverState _saved;
    ObserverState _cleared;

    void Establish() => _storage = new();

    async Task Because()
    {
        (await _storage.Save(new() { Identifier = "legacy" }, Concepts.EventSequences.EventSequenceId.Log, ObserverStateRevision.Absent)).Outcome.ShouldEqual(ObserverStateSaveOutcome.Saved);
        _legacy = await _storage.Get("legacy");

        (await _storage.Save(
            new() { Identifier = "observer", HeldBackDeliveries = [new HeldBackPartition("b", 10UL, 12UL)] },
            Concepts.EventSequences.EventSequenceId.Log,
            ObserverStateRevision.Absent)).Outcome.ShouldEqual(ObserverStateSaveOutcome.Saved);
        _saved = await _storage.Get("observer");

        (await _storage.Save(
            _saved with { HeldBackDeliveries = [] },
            Concepts.EventSequences.EventSequenceId.Log,
            (await _storage.GetVersioned("observer")).Revision)).Outcome.ShouldEqual(ObserverStateSaveOutcome.Saved);
        _cleared = await _storage.Get("observer");
    }

    [Fact] void should_leave_legacy_state_without_held_back_deliveries() => _legacy.HeldBackDeliveries.ShouldBeNull();
    [Fact] void should_keep_the_held_back_range() => _saved.HeldBackDeliveries.Single().Last.Value.ShouldEqual(12UL);
    [Fact] void should_clear_the_held_back_deliveries() => _cleared.HeldBackDeliveries.ShouldBeEmpty();

    void Destroy() => _storage.Dispose();
}
