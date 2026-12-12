// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Branches;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.for_Observer.when_subscribing;

/// <summary>
/// An observer of the branch What-if that has already processed up to 42 is replaying from the start: it keeps its
/// position, so a replay reads main up to the fork point before the branch's own events.
/// </summary>
public class and_it_is_an_existing_observer_of_a_branch : given.an_observer_under_a_mismatching_key
{
    static readonly BranchScope _branch = BranchScope.ForBranch("tenant-a", BranchOrigin.Main, "what-if");
    IBranchCatalog _catalog;

    protected override ObserverKey _observerKey => new(_observerId, "shop", _branch.ScopedNamespace, EventSequenceId.Log);

    protected override void ConfigureProbes(TestKitSilo silo)
    {
        _catalog = Substitute.For<IBranchCatalog>();
        silo.AddProbe(_ => _catalog);
    }

    Task Because() => _observer.Subscribe<ObserverSubscriber>(ObserverType.Reactor, [], SiloAddress.Zero);

    [Fact] void should_keep_its_position() => _persistedStateStorage!.PersistedState.NextEventSequenceNumber.ShouldEqual<EventSequenceNumber>(43UL);
    [Fact] void should_not_look_for_the_fork_point() => _catalog.DidNotReceive().Find(Arg.Any<BranchScope>());
}
