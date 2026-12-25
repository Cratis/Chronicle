// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.given;

/// <summary>
/// The existing partition step fixture, wired to a real observer and a shared event sequence.
/// </summary>
public class a_partition_step_run : Jobs.for_HandleEventsForPartition.given.a_performing_job_step
{
    public async Task<JobStepResult> Run(
        IObserver observer,
        ObserverSubscription subscription,
        IObserverSubscriber subscriber,
        an_in_memory_event_sequence events,
        HandleEventsForPartitionArguments arguments,
        Func<Exception>? failureAfterReading = null,
        int attempts = 1)
    {
        var sequence = _storage.GetEventStore(arguments.ObserverKey.EventStore).GetNamespace(arguments.ObserverKey.Namespace).GetEventSequence(arguments.ObserverKey.EventSequenceId);
        sequence.GetRange(Arg.Any<EventSequenceNumber>(), Arg.Any<EventSequenceNumber>(), Arg.Any<EventSourceId>(), Arg.Any<IEnumerable<EventType>>(), Arg.Any<IEnumerable<Tag>?>(), Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult<IEventCursor>(new an_event_cursor_that_reads_once(
                events.Between(call.ArgAt<EventSequenceNumber>(0), call.ArgAt<EventSequenceNumber>(1), call.ArgAt<EventSourceId>(2)),
                failureAfterReading)));

        _observer = observer;
        _jobStep.SetupForTesting(observer, subscriber, arguments.Partition.Value.ToString()!, subscription);
        _performState.ObserverKey = arguments.ObserverKey;
        _performState.Partition = arguments.Partition;
        _performState.StartEventSequenceNumber = arguments.StartEventSequenceNumber;
        _performState.EndEventSequenceNumber = arguments.EndEventSequenceNumber;
        _performState.EventObservationState = arguments.EventObservationState;
        _performState.EventTypes = arguments.EventTypes;
        _performState.ReaderScope = arguments.ReaderScope;
        _performState.EpisodeId = arguments.EpisodeId;
        _performState.DeferralId = arguments.DeferralId;
        _performState.ReplayEpoch = arguments.ReplayEpoch;
        _performState.RecoveryToken = arguments.RecoveryToken;

        var result = await _jobStep.InvokePerformStep(_performState);
        for (var attempt = 1; attempt < attempts; attempt++)
        {
            result = await _jobStep.InvokePerformStep(_performState);
        }

        return result.Match(_ => _, exception => throw exception);
    }
}
