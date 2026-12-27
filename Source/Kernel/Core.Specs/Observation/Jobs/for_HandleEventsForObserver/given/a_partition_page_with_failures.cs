// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.given;

public class a_partition_page_with_failures : a_partition_page_job_step
{
    protected static readonly Key _first = "first";
    protected static readonly Key _second = "second";
    protected static readonly Key _third = "third";

    /// <summary>
    /// The stored progress each time the step confirmed its writes or recorded a failure, in the order it happened.
    /// </summary>
    protected readonly List<EventSequenceNumber> _storedProgress = [];

    /// <summary>
    /// The stored progress at the moment each partition was recorded as failed.
    /// </summary>
    protected readonly Dictionary<Key, EventSequenceNumber> _storedProgressWhenFailed = [];

    void Establish()
    {
        _observerServiceClient.FlushAllFor(Arg.Any<ObserverDetails>(), Arg.Any<bool>()).Returns(_ =>
        {
            _storedProgress.Add(_performState.LastSuccessfullyHandledEventSequenceNumber);
            return Task.FromResult<IReadOnlyDictionary<SiloAddress, Guid[]>>(new Dictionary<SiloAddress, Guid[]> { [SiloAddress.Zero] = [] });
        });
        WhenRecordedAsFailed(_first, () => { });
        WhenRecordedAsFailed(_second, () => { });
    }

    protected void Events(params (EventSequenceNumber SequenceNumber, Key Partition)[] events) =>
        _eventCursor.Current.Returns([.. events.Select(_ => CreateEvent(_.SequenceNumber, _.Partition.ToString()))]);

    protected void Answers(ObserverSubscriberResult first, ObserverSubscriberResult second, ObserverSubscriberResult? third = null) =>
        _pageSubscriber.OnNextPartitions(Arg.Any<IReadOnlyList<ObserverPartitionBatch>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(new ObserverPageResult(new Dictionary<Key, ObserverSubscriberResult> { [_first] = first, [_second] = second, [_third] = third ?? ObserverSubscriberResult.Ok(EventSequenceNumber.Unavailable) }));

    protected void WhenRecordedAsFailed(Key partition, Action action) =>
        _observer.PartitionFailed(partition, Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<string>>(), Arg.Any<string>(), Arg.Any<FailureKind>()).Returns(_ =>
        {
            _storedProgress.Add(_performState.LastSuccessfullyHandledEventSequenceNumber);
            _storedProgressWhenFailed[partition] = _performState.LastSuccessfullyHandledEventSequenceNumber;
            action();
            return Task.CompletedTask;
        });
}
