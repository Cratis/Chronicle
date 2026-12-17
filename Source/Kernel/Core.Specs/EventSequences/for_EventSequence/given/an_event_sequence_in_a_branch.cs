// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Branches;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Orleans.TestKit;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.given;

public class an_event_sequence_in_a_branch : an_event_sequence
{
    protected static readonly EventSequenceNumber _forkPoint = 41UL;
    protected static readonly BranchScope _scope = BranchScope.ForBranch(EventStoreNamespace, BranchOrigin.Main, "run-1");
    protected IBranchCatalog _catalog;
    protected BranchDescriptor _branch;

    protected override EventStoreNamespaceName Namespace => _scope.ScopedNamespace;

    protected override void ConfigureSequenceName()
    {
        _branch = BranchDescriptor.ForBranch("Simulation", "run-1", BranchOrigin.Main, _forkPoint, [], new(TimeSpan.FromHours(1), TimeSpan.FromHours(1)), DateTimeOffset.UtcNow);
        _catalog = Substitute.For<IBranchCatalog>();
        _catalog.EnsureWritable(Arg.Any<BranchScope>(), Arg.Any<EventSequenceId>()).Returns(_ => _branch);
        _silo.AddProbe(_ => _catalog);
    }
}
