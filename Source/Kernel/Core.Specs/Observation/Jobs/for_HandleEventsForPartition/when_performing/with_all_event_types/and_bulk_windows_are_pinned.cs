// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Projections;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_performing.with_all_event_types;

public class and_bulk_windows_are_pinned : given.a_wildcard_replay
{
    void Establish()
    {
        _registerOnBatch = 2;
        var projection = Substitute.For<ICollapsingProjectionObserverSubscriber>();
        RecordDelivery(projection);
        var subscription = new ObserverSubscription(
            "observer-id", _performState.ObserverKey, [], typeof(ICollapsingProjectionObserverSubscriber), SiloAddress.Zero);
        _observer.GetSubscription().Returns(subscription);
        _jobStep.SetupForTesting(_observer, projection, "some-partition", subscription);

        IReadOnlyDictionary<SiloAddress, Guid[]> pinned = new Dictionary<SiloAddress, Guid[]> { [SiloAddress.Zero] = [Guid.NewGuid()] };
        IReadOnlyDictionary<SiloAddress, Guid[]> lost = new Dictionary<SiloAddress, Guid[]> { [SiloAddress.Zero] = [] };
        _observerServiceClient.FlushAllFor(Arg.Any<ObserverDetails>(), Arg.Any<bool>())
            .Returns(_ => Task.FromResult(_registered ? lost : pinned));
    }

    Task Because() => PerformStep();

    [Fact] void should_reopen_the_range() => _ranges.Count.ShouldEqual(2);
    [Fact] void should_detect_the_lost_window_after_reopening() => _succeeded.ShouldBeFalse();
    [Fact] void should_keep_the_last_durable_checkpoint() => _stateStorage.State.LastSuccessfullyHandledEventSequenceNumber.ShouldEqual((EventSequenceNumber)10UL);
}
