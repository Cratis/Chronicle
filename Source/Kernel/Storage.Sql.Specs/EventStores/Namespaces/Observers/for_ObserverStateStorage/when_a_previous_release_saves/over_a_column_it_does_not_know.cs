// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Storage.Observation;
using KernelObserverState = Cratis.Chronicle.Storage.Observation.ObserverState;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Observers.for_ObserverStateStorage.when_a_previous_release_saves;

/// <summary>
/// A kernel before the partition repairs column relates to that column the way this kernel relates to a column added after it.
/// </summary>
public class over_a_column_it_does_not_know : given.an_observer_state_storage
{
    KernelObserverState _saved;
    object _unknownColumn;

    async Task Establish()
    {
        (await _storage.Save(new() { Identifier = "observer" }, EventSequenceId.Log, ObserverStateRevision.Absent)).Outcome.ShouldEqual(ObserverStateSaveOutcome.Saved);
        await using var alter = _connection.CreateCommand();
        alter.CommandText = "ALTER TABLE Observers ADD COLUMN AddedLater TEXT NULL; UPDATE Observers SET AddedLater = 'requests'";
        await alter.ExecuteNonQueryAsync();
    }

    async Task Because()
    {
        var stored = await _storage.GetVersioned("observer");
        (await _storage.Save(stored.State with { NextEventSequenceNumber = 43 }, EventSequenceId.Log, stored.Revision)).Outcome.ShouldEqual(ObserverStateSaveOutcome.Saved);
        _saved = await _storage.Get("observer");
        await using var read = _connection.CreateCommand();
        read.CommandText = "SELECT AddedLater FROM Observers";
        _unknownColumn = (await read.ExecuteScalarAsync())!;
    }

    [Fact] void should_save_its_own_state() => _saved.NextEventSequenceNumber.Value.ShouldEqual(43UL);
    [Fact] void should_leave_the_unknown_column_in_place() => _unknownColumn.ShouldEqual("requests");
}
