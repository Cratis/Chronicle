// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Observation.Reactors.Clients;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.for_Observer.when_handing_off_to_live_after_catch_up.given;

public class a_paged_reactor_catching_up_behind_the_tail : an_observer_concluding_catch_up_behind_the_tail
{
    protected IEnumerable<ulong> Delivered => _delivered.Select(_ => _.Context.SequenceNumber.Value);

    protected override void ConfigureProbes(TestKitSilo silo)
    {
        var reactor = Substitute.For<IReactorPageObserverSubscriber>();
        _reactor = reactor;
        silo.AddProbe(_ => reactor);
        base.ConfigureProbes(silo);
    }

    async Task Establish()
    {
        // Reactors from the .NET client take pages, so their catch-up walks every partition in one job.
        var subscription = await _observer.GetSubscription();
        _observer.SetSubscription(subscription with { SubscriberType = typeof(IReactorPageObserverSubscriber) });
    }

    protected async Task Append(ulong sequenceNumber)
    {
        var @event = EventAt(sequenceNumber);
        _log.Add(@event);
        await _observer.Handle("p", [@event]);
    }

    protected void ShouldNotHaveStartedARepair() => _jobsManager.DidNotReceive()
        .Start<ICatchUpObserverPartition, CatchUpObserverPartitionRequest>(Arg.Any<CatchUpObserverPartitionRequest>());
}
