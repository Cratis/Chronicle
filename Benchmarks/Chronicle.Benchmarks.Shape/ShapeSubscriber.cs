// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Events;
using Cratis.Chronicle.Contracts.Observation;
using Cratis.Chronicle.Contracts.Observation.Reactors;
using Cratis.Chronicle.Contracts.Observation.Reducers;

namespace Cratis.Chronicle.Benchmarks.Shape;

/// <summary>
/// Simulates a subscriber without running application reactors or reducers.
/// </summary>
public sealed class ShapeSubscriber
{
    readonly ShapeSubscriberMode _mode;
    readonly TimeSpan _delay;
    readonly TimeProvider _timeProvider;

    ShapeSubscriber(ShapeSubscriberMode mode, TimeSpan delay, TimeProvider timeProvider)
    {
        _mode = mode;
        _delay = delay;
        _timeProvider = timeProvider;
    }

    /// <summary>
    /// Creates a subscriber that answers deliveries immediately.
    /// </summary>
    /// <returns>The subscriber.</returns>
    public static ShapeSubscriber Answering() => new(ShapeSubscriberMode.Answer, TimeSpan.Zero, TimeProvider.System);

    /// <summary>
    /// Creates a subscriber that answers deliveries after a delay.
    /// </summary>
    /// <param name="delay">The time to wait before answering.</param>
    /// <param name="timeProvider">The clock used for the delay.</param>
    /// <returns>The subscriber.</returns>
    public static ShapeSubscriber Delaying(TimeSpan delay, TimeProvider timeProvider) => new(ShapeSubscriberMode.Delay, delay, timeProvider);

    /// <summary>
    /// Creates a subscriber that waits for cancellation without answering.
    /// </summary>
    /// <returns>The subscriber.</returns>
    public static ShapeSubscriber NeverAnswering() => new(ShapeSubscriberMode.Never, TimeSpan.Zero, TimeProvider.System);

    /// <summary>
    /// Acknowledges a reactor delivery according to the configured mode.
    /// </summary>
    /// <param name="delivery">The delivered events.</param>
    /// <param name="cancellationToken">The token that cancels a pending answer.</param>
    /// <returns>The result of observing the delivery.</returns>
    public async Task<ReactorResult> Answer(EventsToObserve delivery, CancellationToken cancellationToken)
    {
        await WaitToAnswer(cancellationToken).ConfigureAwait(false);

        return delivery.Partitions.Count > 0
            ? new()
            {
                DeliveryId = delivery.DeliveryId,
                Partitions = [.. delivery.Partitions.Select(partition => AnswerPartition(partition.Partition, partition.Events))]
            }
            : new()
            {
                DeliveryId = delivery.DeliveryId,
                Partition = delivery.Partition!, // Echo the partition unchanged, including omission, as the .NET client does.
                State = ObservationState.Success,
                LastSuccessfulObservation = LastObserved(delivery.Events),
                ExceptionStackTrace = string.Empty
            };
    }

    /// <summary>
    /// Acknowledges a reducer delivery without changing its read-model state.
    /// </summary>
    /// <param name="delivery">The delivered events and initial state.</param>
    /// <param name="cancellationToken">The token that cancels a pending answer.</param>
    /// <returns>The result of observing the delivery.</returns>
    public async Task<ReducerResult> Answer(ReduceOperationMessage delivery, CancellationToken cancellationToken)
    {
        await WaitToAnswer(cancellationToken).ConfigureAwait(false);

        return delivery.Partitions.Count > 0
            ? new()
            {
                DeliveryId = delivery.DeliveryId,
                Partitions = [.. delivery.Partitions.Select(partition => AnswerPartition(partition.Partition, partition.Events, partition.InitialState ?? "{}"))]
            }
            : new()
            {
                DeliveryId = delivery.DeliveryId,
                Partition = delivery.Partition!, // Echo the partition unchanged, including omission, as the .NET client does.
                State = ObservationState.Success,
                LastSuccessfulObservation = LastObserved(delivery.Events),
                ExceptionStackTrace = string.Empty,
                ReadModelState = delivery.InitialState ?? "{}"
            };
    }

    static PartitionResult AnswerPartition(string? partition, IList<AppendedEvent> events, string? readModelState = null) => new()
    {
        Partition = partition ?? string.Empty,
        State = ObservationState.Success,
        LastSuccessfulObservation = LastObserved(events),
        ExceptionStackTrace = string.Empty,
        ReadModelState = readModelState
    };

    static ulong LastObserved(IList<AppendedEvent> events) =>
        events.Count == 0 ? ulong.MaxValue : events[^1].Context.SequenceNumber; // Empty deliveries use the unavailable sequence number.

    Task WaitToAnswer(CancellationToken cancellationToken) => _mode switch
    {
        ShapeSubscriberMode.Delay => Task.Delay(_delay, _timeProvider, cancellationToken),
        ShapeSubscriberMode.Never => Task.Delay(Timeout.InfiniteTimeSpan, _timeProvider, cancellationToken),
        _ => Task.CompletedTask
    };
}
