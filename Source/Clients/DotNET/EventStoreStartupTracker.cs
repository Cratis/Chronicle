// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Runtime.InteropServices;

namespace Cratis.Chronicle;

/// <summary>Publishes local startup observations without making readers wait for a writer or the connection.</summary>
/// <param name="timeProvider">Clock for projection traffic observations.</param>
internal sealed class EventStoreStartupTracker(TimeProvider timeProvider)
{
    static readonly ImmutableHashSet<RegistrationArtifactKind> _empty = [];
    static readonly ImmutableHashSet<RegistrationArtifactKind> _eventTypesOnly = [RegistrationArtifactKind.EventType];
    static readonly ImmutableHashSet<RegistrationArtifactKind> _inline =
    [
        RegistrationArtifactKind.EventType,
        RegistrationArtifactKind.EventSource,
        RegistrationArtifactKind.ReadModel,
        RegistrationArtifactKind.Constraint,
        RegistrationArtifactKind.Projection,
        RegistrationArtifactKind.ExternalSubscription,
        RegistrationArtifactKind.SeedData
    ];
    static readonly ImmutableHashSet<RegistrationArtifactKind> _inlineWithHosting =
        _inline.Union([RegistrationArtifactKind.Reactor, RegistrationArtifactKind.Reducer, RegistrationArtifactKind.Occurrence]);

    readonly Lock _sync = new();
    readonly AsyncLocal<long?> _registrationEpoch = new();
    volatile Observation _observation = new(EventStoreStartupState.Connecting, _empty, null, ImmutableSortedDictionary<long, ProjectionCall>.Empty, 0, 0, false);
    long _nextCallId;

    /// <summary>Gets the status for an unknown or retired store.</summary>
    internal static EventStoreStartupStatus NotStarted { get; } = new(EventStoreStartupState.NotStarted, _empty, null, null);

    /// <summary>Gets the status retained when a store fails to open.</summary>
    internal static EventStoreStartupStatus FailedOpen { get; } = new(EventStoreStartupState.Failed, _empty, null, null);

    /// <summary>Gets the current connection epoch.</summary>
    internal long ConnectionEpoch => _observation.Epoch;

    /// <summary>Gets the connection epoch that owns a projection interaction.</summary>
    internal long ProjectionEpoch => _registrationEpoch.Value ?? _observation.Epoch;

    /// <summary>Tracks the duration of a submission without treating acceptance as application.</summary>
    /// <param name="tracker">Startup tracker for the owning store, if any.</param>
    /// <param name="submit">The submission RPC.</param>
    /// <returns>The RPC task.</returns>
    internal static async Task ObserveProjectionSubmission(EventStoreStartupTracker? tracker, Func<Task> submit)
    {
        if (tracker is null)
        {
            await submit();
            return;
        }

        var id = tracker.BeginCall();
        try
        {
            await submit();
        }
        finally
        {
            tracker.EndCall(id, false);
        }
    }

    /// <summary>Tracks an individual RPC and records qualifying replies in the epoch that sent it.</summary>
    /// <typeparam name="T">The reply type.</typeparam>
    /// <param name="tracker">Startup tracker for the owning store, if any.</param>
    /// <param name="call">The RPC to observe.</param>
    /// <param name="qualifies">Additional eligibility for a non-null reply to count as evidence.</param>
    /// <param name="registrationEpoch">Epoch of the original submission when requesting its status.</param>
    /// <returns>The RPC reply.</returns>
    internal static async Task<T> ObserveProjectionReply<T>(
        EventStoreStartupTracker? tracker,
        Func<Task<T>> call,
        Func<T, bool>? qualifies = null,
        long? registrationEpoch = null)
    {
        if (tracker is null) return await call();

        var id = tracker.BeginCall(registrationEpoch);
        var succeeded = false;
        try
        {
            var result = await call();
            succeeded = result is not null && (qualifies?.Invoke(result) ?? true);
            return result;
        }
        finally
        {
            tracker.EndCall(id, succeeded);
        }
    }

    /// <summary>Reads one snapshot without acquiring the writer lock.</summary>
    /// <returns>The observed startup state and projection evidence.</returns>
    internal EventStoreStartupStatus Read()
    {
        var observation = _observation;
        if (observation.Retired) return NotStarted;

        var age = observation.Calls.IsEmpty ? (TimeSpan?)null : timeProvider.GetElapsedTime(observation.Calls.First().Value.Start);
        return new(observation.State, observation.Pending, observation.LastSuccess, age);
    }

    /// <summary>Invalidates readiness and success evidence without removing outstanding calls.</summary>
    internal void Disconnect()
    {
        lock (_sync)
        {
            _observation = _observation with
            {
                State = EventStoreStartupState.Connecting,
                Pending = _empty,
                LastSuccess = null,
                Epoch = _observation.Epoch + 1
            };
        }
    }

    /// <summary>Marks a connected manual store as waiting for registration.</summary>
    internal void AwaitManualRegistration()
    {
        lock (_sync)
        {
            if (_observation.State == EventStoreStartupState.Connecting)
            {
                _observation = _observation with { State = EventStoreStartupState.NotStarted };
            }
        }
    }

    /// <summary>Publishes failure for a store that will not open.</summary>
    internal void FailOpen()
    {
        lock (_sync)
        {
            _observation = _observation with { State = EventStoreStartupState.Failed, Pending = _empty, LastSuccess = null };
        }
    }

    /// <summary>Stops publishing status for a retired namespace.</summary>
    internal void Retire()
    {
        lock (_sync)
        {
            _observation = _observation with { Retired = true, LastSuccess = null, Pending = _empty };
        }
    }

    /// <summary>Publishes the work that the current registration attempt will perform.</summary>
    /// <param name="epoch">Connection epoch that owns the registration.</param>
    /// <param name="mode">Mode used by the store.</param>
    /// <param name="hostsClientObservers">Whether the client can host observers.</param>
    /// <returns>The attempt identifier, or null for a retired or superseded registration.</returns>
    internal long? BeginAttempt(long epoch, RegistrationMode mode, bool hostsClientObservers)
    {
        lock (_sync)
        {
            if (!OwnsEpoch(epoch)) return null;

            var pending = mode switch
            {
                RegistrationMode.AtDeployment => _empty,
                RegistrationMode.EventTypesOnly => _eventTypesOnly,
                _ => hostsClientObservers ? _inlineWithHosting : _inline
            };
            var attempt = _observation.Attempt + 1;
            _observation = _observation with { State = EventStoreStartupState.Registering, Pending = pending, Attempt = attempt };
            return attempt;
        }
    }

    /// <summary>Keeps preparation and its effects attributed to the startup connection epoch.</summary>
    /// <param name="epoch">Connection epoch that owns the operation.</param>
    /// <param name="prepareAndRegister">Preparation and any registration effects performed under it.</param>
    /// <returns>The operation task.</returns>
    internal Task TrackRegistrationPreparation(long epoch, Func<Task> prepareAndRegister)
    {
        // Start the work in this epoch's context without changing the task or turning synchronous throws into faults.
        var previous = _registrationEpoch.Value;
        _registrationEpoch.Value = epoch;
        Task operation;
        try
        {
            operation = prepareAndRegister();
        }
        finally
        {
            _registrationEpoch.Value = previous;
        }

        return operation;
    }

    /// <summary>Publishes a current local preparation failure attributed to startup.</summary>
    internal void FailLocalPreparation()
    {
        if (_registrationEpoch.Value is { } epoch) FinishRegistration(epoch, EventStoreStartupState.Failed);
    }

    /// <summary>Publishes the outcome of a current registration.</summary>
    /// <param name="epoch">Connection epoch that owns the registration.</param>
    /// <param name="state">Final startup state to publish.</param>
    internal void FinishRegistration(long epoch, EventStoreStartupState state)
    {
        lock (_sync)
        {
            if (!OwnsEpoch(epoch)) return;
            if (_observation.State == EventStoreStartupState.Failed && state != EventStoreStartupState.Failed) return;

            _observation = _observation with { State = state, Pending = _empty };
        }
    }

    /// <summary>Removes an artifact kind from pending work after its operation succeeds.</summary>
    /// <param name="operation">The artifact operation.</param>
    /// <param name="epoch">Connection epoch that owns the registration.</param>
    /// <param name="attempt">Registration attempt that ran the operation.</param>
    /// <param name="kind">Kind of work completed.</param>
    /// <returns>The observed operation task.</returns>
    internal async Task CompleteArtifact(Task operation, long epoch, long attempt, RegistrationArtifactKind kind)
    {
        await operation;
        lock (_sync)
        {
            if (!OwnsEpoch(epoch) || _observation.Attempt != attempt) return;
            if (_observation.State != EventStoreStartupState.Registering) return;

            _observation = _observation with { Pending = _observation.Pending.Remove(kind) };
        }
    }

    bool OwnsEpoch(long epoch) => !_observation.Retired && _observation.Epoch == epoch;

    long BeginCall(long? registrationEpoch = null)
    {
        lock (_sync)
        {
            var id = ++_nextCallId;
            var call = new ProjectionCall(timeProvider.GetTimestamp(), registrationEpoch ?? ProjectionEpoch);
            _observation = _observation with { Calls = _observation.Calls.Add(id, call) };
            return id;
        }
    }

    void EndCall(long id, bool succeeded)
    {
        lock (_sync)
        {
            var observation = _observation;
            var lastSuccess = succeeded && OwnsEpoch(observation.Calls[id].Epoch)
                ? timeProvider.GetUtcNow()
                : observation.LastSuccess;
            _observation = observation with { Calls = observation.Calls.Remove(id), LastSuccess = lastSuccess };
        }
    }

    [StructLayout(LayoutKind.Auto)]
    readonly record struct ProjectionCall(long Start, long Epoch);

    sealed record Observation(
        EventStoreStartupState State,
        ImmutableHashSet<RegistrationArtifactKind> Pending,
        DateTimeOffset? LastSuccess,
        ImmutableSortedDictionary<long, ProjectionCall> Calls,
        long Epoch,
        long Attempt,
        bool Retired);
}
