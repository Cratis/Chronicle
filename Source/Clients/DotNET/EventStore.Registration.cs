// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Runtime.ExceptionServices;
using Cratis.Chronicle.Contracts.Namespaces;
using Cratis.Chronicle.Contracts.Queries;
using Cratis.Chronicle.Discovery;
using Cratis.Chronicle.Registrations;

namespace Cratis.Chronicle;

public partial class EventStore
{
    /// <summary>
    /// The most registration stages sent to the kernel at the same time. Up to five can be sent side by side.
    /// </summary>
    internal const int MaxConcurrentRegistrationStages = 4;

    object? _registrationSync;
    Task? _registrationTask;
    long _disconnectEpoch;
    long _publishedDisconnectEpoch;
    (long Epoch, bool Success)? _startupRegistrationResult;
    long _startupAdmissionEpoch;

    /// <summary>
    /// Gets whether this event store was retired because its namespace was removed while the client was disconnected.
    /// A retired event store does not register again, and the client creates a new one if the namespace is used again.
    /// </summary>
    internal bool IsRetired { get; private set; }

    /// <summary>
    /// Gets or sets how the wait before registering again for a reconnect is carried out. Waits on the clock when not set.
    /// </summary>
    internal Func<TimeSpan, Task>? RegistrationRejoinDelay { get; set; }

    object BackgroundRegistrationRetrySync => LazyInitializer.EnsureInitialized(ref _backgroundRegistrationRetrySyncObject);

    object RegistrationSync => LazyInitializer.EnsureInitialized(ref _registrationSync);

    /// <summary>
    /// Gets the bound on how many registration stages are sent to the kernel at the same time. Registration shares
    /// its channel with the keep-alive, which must not have to queue behind it.
    /// </summary>
    SemaphoreSlim RegistrationFanOut => LazyInitializer.EnsureInitialized(ref _registrationFanOut, () => new SemaphoreSlim(MaxConcurrentRegistrationStages));

    /// <summary>Records that a connected manual store still needs explicit registration.</summary>
    /// <returns>A completed notification task.</returns>
    internal Task AwaitManualStartupRegistration()
    {
        lock (RegistrationSync)
        {
            if (Connection.Lifecycle.IsConnected) StartupTracker?.AwaitManualRegistration();
        }

        return Task.CompletedTask;
    }

    /// <summary>
    /// Register after the connection was made, unless this is a reconnect and the namespace was removed meanwhile.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    internal async Task RegisterAfterConnect()
    {
        // Registering in a namespace creates it. After a reconnect that would bring back a namespace that was removed
        // while this client was away - with its observers and, on first use, its data - so a namespace the kernel no
        // longer lists is let go instead. Failing to ask is not a reason to let go: register as usual.
        if (Interlocked.Read(ref _disconnectEpoch) > 0 && Namespace != EventStoreNamespaceName.Default && await WasNamespaceRemoved())
        {
            StartupTracker?.Retire();
            IsRetired = true;
            DetachAutomaticRegistration();
            return;
        }

        await RegisterAll();
    }

    (long Epoch, long StartupEpoch) BeginRegistrationPass()
    {
        lock (RegistrationSync)
        {
            var startupEpoch = 0L;
            if (StartupTracker is { } tracker)
            {
                // A shared automatic flight can start a pass in a newer epoch before the transport reconnects.
                startupEpoch = _autoDiscoverAndRegister ? tracker.ConnectionEpoch : _startupAdmissionEpoch;
                if (Connection.Lifecycle.IsConnected) BeginStartupAttempt(startupEpoch);
            }

            return (_disconnectEpoch, startupEpoch);
        }
    }

    long? BeginStartupAttempt(long epoch) => StartupTracker?.BeginAttempt(epoch, _registrationMode, ClientObserverHosting.IsAvailable(Connection));

    Task CompleteStartupArtifact(Task operation, (long Epoch, long? Id) attempt, RegistrationArtifactKind kind) =>
        StartupTracker is { } tracker && attempt.Id is { } id ? tracker.CompleteArtifact(operation, attempt.Epoch, id, kind) : operation;

    Task MarkManualStartupDisconnected()
    {
        lock (RegistrationSync)
        {
            StartupTracker?.Disconnect();
        }

        return Task.CompletedTask;
    }

    async Task<bool> WasNamespaceRemoved()
    {
        try
        {
            var namespaces = await _servicesAccessor.Services.Namespaces.AllNamespaces(new AllNamespacesRequest { EventStore = _eventStoreName }).EnsureSuccess();
            return !namespaces.Any(_ => string.Equals(_.Name, Namespace.Value, StringComparison.OrdinalIgnoreCase));
        }
        catch (Exception)
        {
            return false;
        }
    }

    Task MarkRegistrationAfterDisconnect()
    {
        lock (RegistrationSync)
        {
            _disconnectEpoch++;
            StartupTracker?.Disconnect();
            Registration = Registration with { IsRegistering = true };
        }

        return Task.CompletedTask;
    }

    async Task CompleteRegistration()
    {
        // Publish the shared task before any work can complete, including constructor-free specification stores.
        await Task.Yield();
        var flight = LazyInitializer.EnsureInitialized(ref _registerAllFlight, () => new SingleFlightRegistration(RegisterAllCore));
        var rejoins = 0;
        while (true)
        {
            // Nothing to wait for the first time around; a reconnect that joined a completed run waits out the backoff.
            await WaitBeforeRegisteringAgain(rejoins);

            Exception? failure = null;
            try
            {
                await flight.Run();
            }
            catch (Exception exception)
            {
                failure = exception;
            }

            lock (RegistrationSync)
            {
                // Also cover a reconnect arriving after publication but before SingleFlightRegistration releases
                // its task. Otherwise that caller joins a finished registration and leaves the flag stuck true.
                if (_publishedDisconnectEpoch != _disconnectEpoch && Connection.Lifecycle.IsConnected)
                {
                    rejoins++;
                    continue;
                }

                Registration = Registration with { IsRegistering = _publishedDisconnectEpoch != _disconnectEpoch };
                if (StartupTracker is { } tracker && _startupRegistrationResult is { } result)
                {
                    var state = EventStoreStartupState.Failed;
                    if (result.Success)
                    {
                        state = Connection.Lifecycle.IsConnected ? EventStoreStartupState.Completed : EventStoreStartupState.Connecting;
                    }

                    tracker.FinishRegistration(result.Epoch, state);
                }

                _registrationTask = null;
            }

            if (failure is not null)
            {
                ExceptionDispatchInfo.Capture(failure).Throw();
            }

            return;
        }
    }

    /// <summary>
    /// Wait out the registration backoff before registering again for a reconnect that joined a registration.
    /// </summary>
    /// <param name="rejoins">How many times in a row a reconnect joined the registration.</param>
    /// <returns>Awaitable task.</returns>
    Task WaitBeforeRegisteringAgain(int rejoins)
    {
        var delay = _registrationBackoff.NextDelay(rejoins);
        if (delay <= TimeSpan.Zero)
        {
            return Task.CompletedTask;
        }

        _logger.WaitingBeforeRegisteringAgain(delay);
        return RegistrationRejoinDelay is { } wait ? wait(delay) : Task.Delay(delay);
    }

    bool PublishRegistration(long epoch, long startupEpoch, IImmutableList<ArtifactIdentityDrift> drift, Exception? runFailure)
    {
        var published = false;

        // Preparation owns the outer lock: its local-failure callback also takes RegistrationSync.
        Preparation.PublishRegistrationOutcome(
            failure =>
            {
                var localFailure = Preparation.LatestVerdict.IsFaulted;
                lock (RegistrationSync)
                {
                    if (epoch != _disconnectEpoch && Connection.Lifecycle.IsConnected && !localFailure &&
                        failure is not (ArtifactIdentityDriftDetected or ArtifactPreparationReentered))
                    {
                        return;
                    }

                    _publishedDisconnectEpoch = epoch;
                    Registration = new RegistrationOutcome(true, _projections.ArtifactRegistrations, failure)
                    {
                        IdentityDrift = drift,
                        IsRegistering = epoch != _disconnectEpoch
                    };
                    if (StartupTracker is { } tracker && tracker.ConnectionEpoch == startupEpoch)
                    {
                        _startupRegistrationResult = (startupEpoch, Registration.IsSuccess);
                    }

                    published = true;
                }
            },
            runFailure);

        return published;
    }
}
