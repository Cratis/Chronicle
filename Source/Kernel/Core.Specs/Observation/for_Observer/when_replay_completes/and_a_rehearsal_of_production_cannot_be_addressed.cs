// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.for_Observer.when_replay_completes;

/// <summary>
/// The catalog holds an entry whose name cannot be addressed. The branch after it is still replayed, and production goes on.
/// </summary>
public class and_a_rehearsal_of_production_cannot_be_addressed : given.an_observer
{
    static readonly EventStoreNamespaceName _production = "tenant-a";
    static readonly BranchDescriptor _rehearsal = BranchDescriptor.ForRehearsal("Staging", false, DateTimeOffset.UnixEpoch) with { Name = "not/valid" };
    static readonly BranchDescriptor _branch = BranchDescriptor.ForBranch("What-if", "what-if", BranchOrigin.Main, 10UL, [], new(TimeSpan.FromHours(1), TimeSpan.FromHours(1)), DateTimeOffset.UnixEpoch);
    readonly IObserver _observerInBranch = Substitute.For<IObserver>();
    Exception _exception;

    protected override ObserverKey _observerKey => new(_observerId, "shop", _production, EventSequenceId.Log);

    protected override void ConfigureProbes(TestKitSilo silo)
    {
        var inBranch = (_observerKey with { Namespace = BranchScope.For(_production, _branch).ScopedNamespace }).ToString();
        silo.AddProbe<IObserver>(identity => identity.ToString() == inBranch ? _observerInBranch : Substitute.For<IObserver>());
    }

    void Establish()
    {
        _definitionStorage.State = _definitionStorage.State with { Type = ObserverType.Projection };
        _eventStoreNamespaceStorage.Branches.GetOpen().Returns([_rehearsal, _branch]);
    }

    async Task Because() => _exception = await Cratis.Specifications.Catch.Exception(() => _observer.ReplayedSuccessfullySince(42UL, new Dictionary<Key, EventSequenceNumber>(), [], DateTimeOffset.UtcNow));

    [Fact] void should_complete_the_replay() => _exception.ShouldBeNull();
    [Fact] void should_replay_the_projection_in_the_branch() => _observerInBranch.Received(1).RequestReplay();
}
