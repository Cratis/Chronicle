// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Branches;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;
using Orleans.TestKit;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_in_a_branch;

public class and_the_first_save_fails : given.an_empty_sequence_with_a_failing_first_snapshot
{
    static readonly BranchScope _scope = BranchScope.ForRehearsal(EventStoreNamespace, "staging");
    IBranchCatalog _catalog;
    Exception _error;

    protected override Concepts.EventStoreNamespaceName Namespace => _scope.ScopedNamespace;

    protected override void ConfigureSequenceName()
    {
        _catalog = Substitute.For<IBranchCatalog>();
        _silo.AddProbe(_ => _catalog);
    }

    async Task Because() => _error = await Catch.Exception(() => AppendAnEvent());

    [Fact] void should_fail_the_append() => _error.ShouldBeOfExactType<given.SimulatedStateWriteError>();
    [Fact] void should_not_admit_the_sequence() => _catalog.DidNotReceive().EnsureWritable(_scope, SequenceId);
    [Fact] void should_not_write_an_event() => _appendedSequenceNumber.ShouldEqual(EventSequenceNumber.Unavailable);
}
