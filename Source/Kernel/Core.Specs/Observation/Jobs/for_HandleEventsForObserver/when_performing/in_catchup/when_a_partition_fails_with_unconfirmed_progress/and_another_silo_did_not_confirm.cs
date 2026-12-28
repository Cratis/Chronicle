// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.when_performing.in_catchup.when_a_partition_fails_with_unconfirmed_progress;

public class and_another_silo_did_not_confirm : given.a_step_with_a_failed_delivery
{
    void Establish()
    {
        ArrangeFailedDelivery(ObserverSubscriberState.Failed, namesWrite: true);
        var marked = Substitute.For<IObserverService>();
        var offline = Substitute.For<IObserverService>();
        marked.FlushFor(Arg.Any<ObserverDetails>(), false).Returns(Task.FromException<Guid[]>(new BulkWindowHasFailedWrites()));
        offline.FlushFor(Arg.Any<ObserverDetails>(), false).Returns(Task.FromException<Guid[]>(new ObserverFlushFailed()));
        Dictionary<SiloAddress, IObserverService> silos = new()
        {
            [SiloAddress.FromParsableString("127.0.0.1:11111@1")] = marked,
            [SiloAddress.FromParsableString("127.0.0.1:11112@1")] = offline
        };
        _observerServiceClient.FlushAllFor(Arg.Any<ObserverDetails>(), false).Returns(
            _ => Task.FromResult(Windows(Guid.Empty)),
            call => ObserverServiceClient.FlushSilosFor(silos, call.Arg<ObserverDetails>(), false));
    }

    async Task Because() => await _jobStep.InvokePerformStep(_performState);

    [Fact] async Task should_not_record_a_named_failure() =>
        await _observer.DidNotReceive().PartitionFailed(Arg.Any<Key>(), Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<string>>(), Arg.Any<string>(), Arg.Any<FailureKind>());

    [Fact] void should_leave_the_checkpoint_alone() => _stateStorage.State.LastSuccessfullyHandledEventSequenceNumber.ShouldEqual(EventSequenceNumber.Unavailable);
}
