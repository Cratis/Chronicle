// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Branches;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Observation;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.for_Observer.when_subscribing;

/// <summary>
/// The branch What-if forked from main at 41. Its event log reads main up to there and then its own events, and its read
/// models start from main's as they were then, so a new observer starts with the branch's own events.
/// </summary>
public class and_it_is_a_new_observer_of_a_branch : given.an_observer_under_a_mismatching_key
{
    static readonly BranchScope _branch = BranchScope.ForBranch("tenant-a", BranchOrigin.Main, "what-if");
    IBranchCatalog _catalog;

    protected override ObserverKey _observerKey => new(_observerId, "shop", _branch.ScopedNamespace, EventSequenceId.Log);

    protected override void ConfigureProbes(TestKitSilo silo)
    {
        _catalog = Substitute.For<IBranchCatalog>();
        _catalog.Find(_branch).Returns(BranchDescriptor.ForBranch("Simulation", "what-if", BranchOrigin.Main, 41UL, [], new(TimeSpan.FromHours(1), TimeSpan.FromHours(1)), DateTimeOffset.UtcNow));
        silo.AddProbe(_ => _catalog);
    }

    void Establish() => _persistedStateStorage!.PersistedState = ObserverState.Empty;

    Task Because() => _observer.Subscribe<ObserverSubscriber>(ObserverType.Reactor, [], SiloAddress.Zero);

    [Fact] void should_start_after_the_fork_point() => _persistedStateStorage!.PersistedState.NextEventSequenceNumber.ShouldEqual<EventSequenceNumber>(42UL);
}
