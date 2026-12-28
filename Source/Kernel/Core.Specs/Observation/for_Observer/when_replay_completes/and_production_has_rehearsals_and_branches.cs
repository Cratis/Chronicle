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
/// A projection of production was replayed, after its definition changed. Definitions are shared, so the rehearsal
/// Staging and the branch What-if rebuild their copies with the new definition too.
/// </summary>
public class and_production_has_rehearsals_and_branches : given.an_observer
{
    static readonly EventStoreNamespaceName _production = "tenant-a";
    static readonly BranchDescriptor _rehearsal = BranchDescriptor.ForRehearsal("Staging", false, DateTimeOffset.UnixEpoch);
    static readonly BranchDescriptor _branch = BranchDescriptor.ForBranch("What-if", "what-if", BranchOrigin.Main, 10UL, [], new(TimeSpan.FromHours(1), TimeSpan.FromHours(1)), DateTimeOffset.UnixEpoch);
    readonly Dictionary<string, IObserver> _scoped = [];

    protected override ObserverKey _observerKey => new(_observerId, "shop", _production, EventSequenceId.Log);

    protected override void ConfigureProbes(TestKitSilo silo)
    {
        foreach (var branch in new[] { _rehearsal, _branch })
        {
            _scoped[KeyIn(branch).ToString()] = Substitute.For<IObserver>();
        }

        silo.AddProbe<IObserver>(identity => _scoped.GetValueOrDefault(identity.ToString()) ?? Substitute.For<IObserver>());
    }

    void Establish()
    {
        _definitionStorage.State = _definitionStorage.State with { Type = ObserverType.Projection };
        _eventStoreNamespaceStorage.Branches.GetOpen().Returns([_rehearsal, _branch]);
    }

    async Task Because() => await _observer.ReplayedSuccessfullySince(42UL, new Dictionary<Key, EventSequenceNumber>(), [], DateTimeOffset.UtcNow);

    [Fact] void should_replay_the_projection_in_the_rehearsal() => _scoped[KeyIn(_rehearsal).ToString()].Received(1).RequestReplay();
    [Fact] void should_replay_the_projection_in_the_branch() => _scoped[KeyIn(_branch).ToString()].Received(1).RequestReplay();

    ObserverKey KeyIn(BranchDescriptor branch) => _observerKey with { Namespace = BranchScope.For(_production, branch).ScopedNamespace };
}
