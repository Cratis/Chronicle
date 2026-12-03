// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Diagnostics;
using Cratis.Chronicle.Diagnostics.Load;

namespace Cratis.Chronicle.Observation;

/// <summary>The optional telemetry and bounded context shared by one delivery's dispatches.</summary>
/// <param name="telemetry">The subscriber-call telemetry, or null when disabled.</param>
/// <param name="eventStore">The event store owning the observer.</param>
/// <param name="observerType">The observer's registered type.</param>
internal readonly struct SubscriberCallMeasurement(ISubscriberCallTelemetry? telemetry, EventStoreName eventStore, ObserverType observerType)
{
    static readonly string[] _outcomeNames = ["ok", "unknown", "deferred", "disconnected", "failed", "timed_out", "response_timed_out", "cancelled"];

    /// <summary>The result values are ordered by precedence when a partition page mixes them.</summary>
    enum Outcome
    {
        Ok = 0,
        Unknown = 1,
        Deferred = 2,
        Disconnected = 3,
        Failed = 4,
        TimedOut = 5,
        ResponseTimedOut = 6,
        Cancelled = 7,
    }

    /// <summary>Gets the observer identity for the pending call and recorded timeouts.</summary>
    internal PendingCallSubject? Subject { get; init; }

    /// <summary>Reads the identity for a prepared job without letting diagnostics fail delivery.</summary>
    /// <param name="observer">The observer doing the work.</param>
    /// <param name="key">The observer's key.</param>
    /// <returns>The observer identity when it is available.</returns>
    internal static async Task<PendingCallSubject?> ReadSubject(IObserver observer, ObserverKey key)
    {
        try
        {
            var information = await observer.GetInformation();
            return information?.Definition is { } definition ? new(key, definition.Type) : null;
        }
        catch (Exception exception) when (ObservationOnlyFailures.CanBeContained(exception))
        {
            return null;
        }
    }

    /// <summary>Starts timing a dispatch that does not already need a timestamp for its deadline.</summary>
    /// <returns>The start timestamp, or zero when not recording.</returns>
    internal long Start() => telemetry is null ? 0 : Stopwatch.GetTimestamp();

    /// <summary>Records a subscriber's answer.</summary>
    /// <param name="started">The dispatch timestamp.</param>
    /// <param name="result">The subscriber's answer.</param>
    internal void Record(long started, ObserverSubscriberResult result)
    {
        if (telemetry is not null) Record(Stopwatch.GetElapsedTime(started), For(result?.State ?? ObserverSubscriberState.None));
    }

    /// <summary>Records a dispatch or wait that threw.</summary>
    /// <param name="started">The dispatch timestamp.</param>
    /// <param name="exception">The exception the caller receives.</param>
    internal void Record(long started, Exception exception)
    {
        if (telemetry is null) return;
        Record(Stopwatch.GetElapsedTime(started), exception switch
        {
            SubscriberCallTimedOut => Outcome.TimedOut,
            SubscriberResponseTimedOut => Outcome.ResponseTimedOut,
            OperationCanceledException => Outcome.Cancelled,
            _ => Outcome.Failed
        });
    }

    /// <summary>Records one outcome for all requested partitions, ignoring answers for unrequested partitions.</summary>
    /// <param name="started">The dispatch timestamp.</param>
    /// <param name="result">The subscriber's answers.</param>
    /// <param name="batches">The requested batches.</param>
    internal void Record(long started, ObserverPageResult result, IReadOnlyList<ObserverPartitionBatch> batches)
    {
        if (telemetry is null) return;
        var elapsed = Stopwatch.GetElapsedTime(started);
        try
        {
            Record(elapsed, For(result, batches));
        }
        catch (Exception exception) when (ObservationOnlyFailures.CanBeContained(exception))
        {
            // Inspecting the page's answers is observation-only too.
        }
    }

    static Outcome For(ObserverSubscriberState state) => state switch
    {
        ObserverSubscriberState.Ok => Outcome.Ok,
        ObserverSubscriberState.Failed => Outcome.Failed,
        ObserverSubscriberState.Disconnected => Outcome.Disconnected,
        ObserverSubscriberState.Deferred => Outcome.Deferred,
        ObserverSubscriberState.None => Outcome.Unknown,
        _ => Outcome.Unknown
    };

    static Outcome For(ObserverPageResult result, IReadOnlyList<ObserverPartitionBatch> batches)
    {
        var outcome = Outcome.Ok;
        for (var index = 0; index < batches.Count; index++)
        {
            if (!result.Results.TryGetValue(batches[index].Partition, out var answer)) return Outcome.Failed;
            var partitionOutcome = For(answer.State);
            if (partitionOutcome == Outcome.Failed) return Outcome.Failed;
            if (partitionOutcome > outcome) outcome = partitionOutcome;
        }

        return outcome;
    }

    void Record(TimeSpan elapsed, Outcome outcome)
    {
        try
        {
            telemetry?.Record(eventStore, observerType, _outcomeNames[(int)outcome], elapsed);
        }
        catch (Exception exception) when (ObservationOnlyFailures.CanBeContained(exception))
        {
            // A failing recorder (including a listener) must not change delivery.
        }
    }
}
