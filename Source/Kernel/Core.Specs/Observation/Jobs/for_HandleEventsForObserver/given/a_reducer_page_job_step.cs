// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Reducers.Clients;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.given;

/// <summary>
/// A whole replay of a client reducer in one sweep over two pages, where the writes of the reducer are held in a bulk window
/// that only a flush for a reducer reports.
/// </summary>
public class a_reducer_page_job_step : a_performing_job_step
{
    protected Guid[] _reducerWindows = [Guid.NewGuid()];

    protected override Configuration.Jobs CreateJobsConfig() => new() { StepCheckpointBatchInterval = 1 };

    protected virtual void BeforeAnsweringTheLastPage()
    {
    }

    void Establish()
    {
        var subscription = new ObserverSubscription("observer-id", _performState.ObserverKey, [], typeof(IReducerPageObserverSubscriber), SiloAddress.Zero);
        _observer.GetSubscription().Returns(subscription);
        var reducer = Substitute.For<IReducerPageObserverSubscriber>();
        _silo.AddProbe<IReducerPageObserverSubscriber>(_ => reducer);
        reducer.OnNextPartitions(Arg.Any<IReadOnlyList<ObserverPartitionBatch>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(call =>
            {
                var batches = call.Arg<IReadOnlyList<ObserverPartitionBatch>>();
                if (batches.Any(batch => batch.Events.Any(@event => @event.Context.SequenceNumber == 3UL)))
                {
                    BeforeAnsweringTheLastPage();
                }

                return new ObserverPageResult(batches.ToDictionary(_ => _.Partition, _ => ObserverSubscriberResult.Ok(_.Events[^1].Context.SequenceNumber)));
            });
        _jobStep.SetupForTesting(_observer, subscription);

        _eventCursor.Current.Returns(
            [CreateEvent(1UL, "module"), CreateEvent(2UL, "feature")],
            [CreateEvent(3UL, "module")]);
        _eventCursor.MoveNext().Returns(Task.FromResult(true), Task.FromResult(true), Task.FromResult(false));

        _observerServiceClient.FlushAllFor(Arg.Any<ObserverDetails>(), Arg.Any<bool>()).Returns(call =>
            Task.FromResult<IReadOnlyDictionary<SiloAddress, Guid[]>>(new Dictionary<SiloAddress, Guid[]>
            {
                [SiloAddress.Zero] = call.Arg<ObserverDetails>().Type == ObserverType.Reducer ? _reducerWindows : []
            }));
    }
}
