// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.EventSequences;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_in_a_branch;

public class and_the_name_is_reserved : given.an_event_sequence_in_a_branch
{
    static readonly BranchScope _rehearsal = BranchScope.ForRehearsal(EventStoreNamespace, "staging");
    Exception _error;

    protected override EventSequenceId SequenceId => "SYSTEM";
    protected override Concepts.EventStoreNamespaceName Namespace => _rehearsal.ScopedNamespace;

    void Establish() => _reservedEventSequenceIds.WellKnownDestinationOf(EventStore, Namespace, SequenceId)
        .Returns((EventSequenceId?)EventSequenceId.System);

    async Task Because() => _error = await Catch.Exception(() => AppendAnEvent());

    [Fact] void should_refuse_the_append() => _error.ShouldBeOfExactType<ReservedEventSequenceName>();
    [Fact] void should_not_register_the_sequence() => StateWrites.ShouldEqual(0);
    [Fact] void should_not_admit_the_sequence() => _catalog.DidNotReceive().EnsureWritable(_rehearsal, SequenceId);
}
