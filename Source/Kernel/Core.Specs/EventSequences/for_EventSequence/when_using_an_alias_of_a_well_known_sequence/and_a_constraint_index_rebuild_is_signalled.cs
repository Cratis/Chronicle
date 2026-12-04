// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events.Constraints;
using Cratis.Chronicle.Concepts.EventSequences;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_using_an_alias_of_a_well_known_sequence;

public class and_a_constraint_index_rebuild_is_signalled : given.an_event_sequence_aliasing_a_well_known_sequence
{
    readonly ConstraintIndexRebuildRunId _runId = new(Guid.NewGuid());
    readonly List<Exception> _errors = [];

    async Task Because()
    {
        Func<Task>[] hooks =
        [
            () => _eventSequence.ConstraintIndexRebuildStarting(_runId, [new ConstraintName("unique")]),
            () => _eventSequence.ConstraintIndexRebuilt(_runId, [new ConstraintName("unique")], ConstraintIndexRebuildOutcome.NothingWritten),
            () => _eventSequence.RefreshConstraints()
        ];
        foreach (var hook in hooks) _errors.Add(await Catch.Exception(hook));
    }

    [Fact] void should_not_fail() => _errors.ShouldEachConformTo(error => error is null);
    [Fact] void should_not_write_state() => StateWrites.ShouldEqual(0);
    [Fact] void should_not_open_sequence_storage() => _namespaceStorage.DidNotReceive().GetEventSequence(Arg.Any<EventSequenceId>());
    [Fact] void should_not_create_indexes() => _eventSequenceStorage.DidNotReceive().EnsureIndexes();
}
