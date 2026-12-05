// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
using Cratis.Chronicle.Storage.Observation;

using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Observers;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.for_ColdStartStorage;

public class when_renaming_observers_with_a_retrying_execution_strategy : given.a_cold_start_database
{
    ObserverStateStorage _storage;
    int _count;
    string _id;

    protected override bool UsesRetryingExecutionStrategy => true;

    async Task Establish()
    {
        _storage = new(Store, Namespace, _database);
        (await _storage.Save(new() { Identifier = "original", NextEventSequenceNumber = new(42) }, Concepts.EventSequences.EventSequenceId.Log, ObserverStateRevision.Absent)).Outcome.ShouldEqual(ObserverStateSaveOutcome.Saved);
    }

    async Task Because()
    {
        await Race(() => _storage.Rename("original", "renamed"), rename: true);
        _count = await _namespace.Observers.CountAsync();
        _id = (await _namespace.Observers.SingleAsync()).Id.Value;
    }

    [Fact] void should_keep_one_row() => _count.ShouldEqual(1);
    [Fact] void should_keep_the_renamed_observer() => _id.ShouldEqual("renamed");
}
