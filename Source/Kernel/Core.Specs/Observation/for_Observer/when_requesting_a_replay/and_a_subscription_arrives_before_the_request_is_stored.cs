// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Branches;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.for_Observer.when_requesting_a_replay;

/// <summary>
/// An observer of a rehearsal asks for admission once to start the replay, and once more to store it when the start was
/// refused. The subscription arrives during the second, so no later subscribe would start the stored replay.
/// </summary>
public class and_a_subscription_arrives_before_the_request_is_stored : given.an_unsubscribed_projection
{
    static readonly BranchScope _rehearsal = BranchScope.ForRehearsal("tenant-a", "Staging");
    ReplayRequestOutcome _outcome;
    int? _admissions;

    protected override ObserverKey _observerKey => new(_observerId, "shop", _rehearsal.ScopedNamespace, EventSequenceId.Log);

    protected override void ConfigureProbes(TestKitSilo silo)
    {
        var catalog = Substitute.For<IBranchCatalog>();
        catalog.TryAdmitRehearsalObserver("staging", Arg.Any<Guid>()).Returns(_ =>
        {
            if (_admissions is not null && ++_admissions == 2)
            {
                _observer.SetSubscription(new(_observerId, _observerKey, [EventType.Unknown], typeof(ObserverSubscriber), SiloAddress.Zero, null));
            }

            return true;
        });
        silo.AddProbe(_ => catalog);
    }

    async Task Because()
    {
        _admissions = 0;
        _outcome = await _observer.RequestReplay();
    }

    [Fact] void should_report_the_replay_as_started() => _outcome.ShouldEqual(ReplayRequestOutcome.Started);
    [Fact] void should_start_exactly_one_replay() => StartedReplays.ShouldEqual(1);
}
