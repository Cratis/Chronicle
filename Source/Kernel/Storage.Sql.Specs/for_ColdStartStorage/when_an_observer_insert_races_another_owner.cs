// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Storage.Observation;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Observers;
using KernelObserverState = Cratis.Chronicle.Storage.Observation.ObserverState;

namespace Cratis.Chronicle.Storage.Sql.for_ColdStartStorage;

public class when_an_observer_insert_races_another_owner : given.a_cold_start_database
{
    readonly EventSequenceId _otherOwner = "another-sequence";
    KernelObserverState _saved;
    ObserverStateSaveResult _loser;
    ObserverStateSaveResult _winner;

    async Task Because()
    {
        var storage = new ObserverStateStorage(Store, Namespace, _database);
        await Race(
            async () => _loser = await storage.Save(new() { Identifier = "observer", NextEventSequenceNumber = new(42) }, EventSequenceId.Log, ObserverStateRevision.Absent),
            async () => _winner = await storage.Save(new() { Identifier = "observer", NextEventSequenceNumber = new(7) }, _otherOwner, ObserverStateRevision.Absent));
        _saved = await storage.Get("observer");
    }

    [Fact] void should_accept_the_winner() => _winner.Outcome.ShouldEqual(ObserverStateSaveOutcome.Saved);
    [Fact] void should_report_a_conflict_on_the_duplicate_key() => _loser.ShouldEqual(ObserverStateSaveResult.Conflict);
    [Fact] void should_keep_the_winners_owner() => _saved.Owner.ShouldEqual(_otherOwner);
    [Fact] void should_keep_the_winners_progress() => _saved.NextEventSequenceNumber.Value.ShouldEqual(7UL);
}
