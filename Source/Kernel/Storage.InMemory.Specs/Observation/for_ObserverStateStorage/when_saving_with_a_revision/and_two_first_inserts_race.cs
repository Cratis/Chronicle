// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Storage.Observation;
using KernelObserverState = Cratis.Chronicle.Storage.Observation.ObserverState;

namespace Cratis.Chronicle.Storage.InMemory.Observation.for_ObserverStateStorage.when_saving_with_a_revision;

public class and_two_first_inserts_race : Specification
{
    readonly ObserverStateStorage _storage = new();
    ObserverStateSaveResult[] _results;

    async Task Because()
    {
        KernelObserverState snapshot = new() { Identifier = "observer" };
        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        async Task<ObserverStateSaveResult> Insert()
        {
            await start.Task;
            return await _storage.Save(snapshot, EventSequenceId.Log, ObserverStateRevision.Absent);
        }

        var first = Insert();
        var second = Insert();
        start.SetResult();
        _results = await Task.WhenAll(first, second);
    }

    [Fact] void should_allow_one_insert() => _results.Count(result => result.Outcome == ObserverStateSaveOutcome.Saved).ShouldEqual(1);
    [Fact] void should_refuse_the_other_insert() => _results.Count(result => result.Outcome == ObserverStateSaveOutcome.RevisionConflict).ShouldEqual(1);
}
