// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Configuration;
using Grpc.Core;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ProtoBuf.Grpc;
using ContractFederatedEvent = Cratis.Chronicle.Contracts.Federation.FederatedEvent;
using ContractPullRequest = Cratis.Chronicle.Contracts.Federation.PullRequest;

namespace Cratis.Chronicle.Federation;

/// <summary>
/// The logic of one federation link: pull a batch from the producer, forward it into the local inbox, and say how long to wait before the next step.
/// One instance serves one binding and holds no state shared with other bindings, so a slow or failing link never affects another.
/// </summary>
/// <param name="bindingId">The binding id.</param>
/// <param name="registry">The federation registry.</param>
/// <param name="status">The federation status.</param>
/// <param name="clients">The factory of producer connections.</param>
/// <param name="inbox">The local inbox.</param>
/// <param name="subscriptions">The local subscriptions.</param>
/// <param name="metrics">The metrics.</param>
/// <param name="options">The Chronicle options.</param>
/// <param name="logger">The logger.</param>
/// <param name="timing">The timing policy.</param>
/// <param name="timeProvider">The time provider.</param>
/// <param name="dialClients">The factory of the connection of a dialer link, or null when the kernel never dials.</param>
/// <param name="serveClient">The dialer's side of producing over the connection of a dialer link, or null when the kernel never dials.</param>
public sealed class FederationLinkPump(
    string bindingId,
    IFederationRegistry registry,
    IFederationStatus status,
    IFederationPullClientFactory clients,
    IFederationInbox inbox,
    IFederationSubscriptions subscriptions,
    IFederationConsumerMetrics metrics,
    IOptions<ChronicleOptions> options,
    ILogger<FederationLinkPump> logger,
    FederationConsumerTiming? timing = null,
    TimeProvider? timeProvider = null,
    IFederationDialClientFactory? dialClients = null,
    FederationServeClient? serveClient = null) : IDisposable
{
    static readonly TimeSpan _reissueCheck = TimeSpan.FromSeconds(2);
    readonly FederationConsumerTiming _timing = timing ?? FederationConsumerTiming.Default;
    readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;
    readonly Lock _serialLookupLock = new();
    Task<string?>? _serialLookup;
    string? _dialSerial;
    string? _deniedSerial;
    DateTimeOffset _deniedUntil;
    DateTimeOffset _nextDeniedServingCheck;
    bool _deniedSettingsReadFailed;
    bool _loggedProbeFailure;
    FederationBindingState? _binding;
    IFederationPullConnection? _connection;
    HashSet<string>? _servedEventTypes;
    ForwardedEventGuard? _guard;
    bool _resumed;
    ulong _cursor;
    FederationResumePoint? _lastForwarded;
    ulong _tail;
    DateTimeOffset? _lastDelivery;
    TimeSpan _backoff = TimeSpan.Zero;

    bool Dials => dialClients is not null && _binding is not null && FederationDial.IsDial(_binding);

    /// <inheritdoc/>
    public void Dispose() => CloseConnection();

    /// <summary>
    /// Do one step of the link.
    /// </summary>
    /// <param name="cancellationToken">Cancellation, when the owner is going away.</param>
    /// <returns>The time to wait before the next step, or null when the link is finished (removed or disabled).</returns>
    public async Task<TimeSpan?> Step(CancellationToken cancellationToken)
    {
        try
        {
            return await StepCore(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            // The connection may be the problem; a fresh one is made after the backoff.
            CloseConnection();
            return Fail(FederationErrorScrubber.Scrub(exception, Secrets()), "pull");
        }
    }

    static ContractPullRequest CreateRequest(FederationBindingState binding, ulong cursor, int limit, IEnumerable<string> eventTypes) => new()
    {
        EventStore = binding.RemoteEventStore,
        Namespace = binding.RemoteNamespace,
        FromSequenceNumber = cursor,
        Limit = limit,
        EventTypes = [.. eventTypes]
    };

    static FederatedEvent ToEvent(ContractFederatedEvent @event) => new(
        @event.SequenceNumber,
        @event.EventType,
        @event.Generation,
        @event.EventSourceType,
        @event.EventSourceId,
        @event.EventStreamType,
        @event.EventStreamId,
        @event.Occurred,
        @event.CorrelationId,
        @event.Subject,
        @event.Content,
        [.. @event.Tags]);

    async Task<TimeSpan?> StepCore(CancellationToken cancellationToken)
    {
        var federation = options.Value.Federation;
        var now = _timeProvider.GetUtcNow();
        var link = await ReadLinkForStep(federation, now, cancellationToken);
        if (link is not { } settings)
        {
            // An unavailable registry after the deadline must not turn the one-shot timer into a tight retry loop.
            return now >= _deniedUntil ? _timing.DeniedServingCheckInterval : DenialDelay(_timeProvider.GetUtcNow());
        }

        var retryingDeniedDial = _deniedUntil != default;
        _deniedUntil = default;
        var (dial, binding) = settings;
        if (binding is null)
        {
            CloseConnection();
            logger.LinkDisabled(bindingId);
            SetStatus(FederationBindingStates.Disabled, null);
            return null;
        }

        if (_binding is not null && _binding != binding)
        {
            CloseConnection();
            if (_binding.TargetEventStore != binding.TargetEventStore ||
                _binding.TargetNamespace != binding.TargetNamespace ||
                _binding.LogicalSource != binding.LogicalSource)
            {
                _resumed = false;
            }
        }

        _binding = binding;

        var selector = new FederationEventSelector(await FederationLocalReads.Within(
            subscriptions.Get(binding), _timeProvider, cancellationToken));
        var dials = dialClients is not null && FederationDial.IsDial(binding);
        var serves = dials && dial.Serve;
        if (!serves)
        {
            StopServing();
        }

        if (selector.EventTypeIds.Count == 0 && !serves)
        {
            // Nothing subscribes: pull nothing rather than everything.
            SetStatus(FederationBindingStates.Idle, null);
            return _timing.PollInterval;
        }

        if (!_resumed)
        {
            // Limit each inbox read, not the whole backward scan, so a large inbox can still make progress.
            await Resume(binding, cancellationToken);
        }

        if (dials && _connection is not null && await ShouldReplaceConnection(retryingDeniedDial, cancellationToken))
        {
            // The kernel renewed its certificate: the next connection presents the new one.
            CloseConnection();
        }

        if (_connection is null)
        {
            SetStatus(FederationBindingStates.Connecting, null);
            if (dials)
            {
                _dialSerial = await FederationLocalReads.Within(
                    dialClients!.GetCurrentSerial(), _timeProvider, cancellationToken);
                _connection = await FederationLocalReads.Within(
                    dialClients.Create(binding), _timeProvider, cancellationToken, static late => late.Dispose());
            }
            else
            {
                _connection = clients.Create(binding);
            }
        }

        if (serves)
        {
            UpdateServing(_connection, binding, dial.ServeEventTypes);
        }

        if (selector.EventTypeIds.Count == 0)
        {
            // Connected only to serve the outbox: there is nothing to pull.
            SetStatus(FederationBindingStates.Idle, null);
            return _timing.PollInterval;
        }

        var request = CreateRequest(binding, _cursor, federation.Limits.MaxBatchSize, selector.EventTypeIds);
        var callOptions = new CallOptions(deadline: _timeProvider.GetUtcNow().UtcDateTime + _timing.PullTimeout, cancellationToken: cancellationToken);
        var result = await _connection.Service
            .Pull(request, new CallContext(callOptions))
            .WaitAsync(_timing.PullTimeout, _timeProvider, cancellationToken);

        if (!result.IsSuccess)
        {
            return Fail("The producer did not complete the pull", "rejected");
        }

        var batch = result.Data;
        switch (batch.Status)
        {
            case FederatedEventBatchStatus.Denied:
                // A revoked link stops here; it is retried only rarely, and never affects another binding. A dialer keeps its connection,
                // because the other direction on it may still be allowed.
                if (!dials)
                {
                    CloseConnection();
                }

                metrics.Error(bindingId, "denied");
                logger.LinkDenied(bindingId);
                if (Dials)
                {
                    status.RecordDialDenied(FederationDialDirection.Pull);
                }

                SetStatus(FederationBindingStates.Denied, "The producer denied the link");
                if (Dials)
                {
                    return StartDenialWindow();
                }

                return _timing.DeniedBackoff;

            case FederatedEventBatchStatus.Throttled:
                metrics.Error(bindingId, "throttled");
                _backoff = _timing.NextBackoff(_backoff);
                SetStatus(FederationBindingStates.Backoff, "The producer throttled the link");
                return _backoff;

            case FederatedEventBatchStatus.Ok:
                return await Forward(binding, selector, batch);

            default:
                return Fail("The producer answered with an unknown status", "protocol");
        }
    }

    TimeSpan StartDenialWindow()
    {
        var now = _timeProvider.GetUtcNow();
        _deniedSerial = _dialSerial;
        _deniedUntil = now + _timing.DeniedBackoff;
        _nextDeniedServingCheck = now + _timing.DeniedServingCheckInterval;
        _deniedSettingsReadFailed = false;
        _loggedProbeFailure = false;
        return DenialDelay(now);
    }

    async Task<(FederationDialOptions Dial, FederationBindingState? Binding)> ReadLinkSettings(
        Configuration.Federation federation,
        CancellationToken cancellationToken)
    {
        var dial = FederationDial.Effective(federation.Dial, federation.Dial.Enabled ? null : await registry.GetToldDial());
        cancellationToken.ThrowIfCancellationRequested();
        var binding = federation.Enabled || dial.Enabled
            ? (await registry.GetBindings()).FirstOrDefault(_ => _.Id == bindingId)
            : null;
        return (dial, binding);
    }

    async Task<(FederationDialOptions Dial, FederationBindingState? Binding)?> ReadLinkForStep(
        Configuration.Federation federation,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (_deniedUntil == default)
        {
            return await FederationLocalReads.Within(
                ReadLinkSettings(federation, cancellationToken), _timeProvider, cancellationToken);
        }

        if (_deniedUntil <= now)
        {
            return await TryReadDeniedSettings(federation, _reissueCheck, cancellationToken);
        }

        if (_nextDeniedServingCheck <= now)
        {
            var refreshed = await ReadSettingsWithinDenial(federation, now, cancellationToken);
            if (refreshed is not { } settings || settings.Binding != _binding)
            {
                return refreshed;
            }

            RefreshDeniedServing(settings.Dial, settings.Binding);
        }

        if (_deniedSettingsReadFailed || !await HasReplacementCertificate(cancellationToken))
        {
            return null;
        }

        // The replacement may have been issued together with new serving settings or a new target binding.
        return await ReadSettingsWithinDenial(federation, _timeProvider.GetUtcNow(), cancellationToken);
    }

    async Task<(FederationDialOptions Dial, FederationBindingState? Binding)?> ReadSettingsWithinDenial(
        Configuration.Federation federation,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var remaining = _deniedUntil - now;
        if (remaining <= TimeSpan.Zero)
        {
            return null;
        }

        _nextDeniedServingCheck = now + _timing.DeniedServingCheckInterval;
        var settings = await TryReadDeniedSettings(federation, remaining < _reissueCheck ? remaining : _reissueCheck, cancellationToken);
        _deniedSettingsReadFailed = settings is null;
        return settings;
    }

    async Task<(FederationDialOptions Dial, FederationBindingState? Binding)?> TryReadDeniedSettings(
        Configuration.Federation federation,
        TimeSpan wait,
        CancellationToken cancellationToken)
    {
        using var timeout = new CancellationTokenSource(wait, _timeProvider);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(timeout.Token, cancellationToken);
        var read = ReadLinkSettings(federation, cancellation.Token);
        try
        {
            return await read.WaitAsync(cancellation.Token);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LinkFailed(bindingId, "serving settings check", FederationErrorScrubber.Scrub(exception, Secrets()));
            return null;
        }
        finally
        {
            if (cancellation.IsCancellationRequested)
            {
                FederationLocalReads.ObserveLateFault(read);
            }
        }
    }

    void RefreshDeniedServing(FederationDialOptions dial, FederationBindingState? binding)
    {
        if (!dial.Serve)
        {
            StopServing();
        }
        else if (_connection is not null && binding is not null)
        {
            UpdateServing(_connection, binding, dial.ServeEventTypes);
        }
    }

    TimeSpan UntilDenialCheck(DateTimeOffset now) =>
        (_nextDeniedServingCheck < _deniedUntil ? _nextDeniedServingCheck : _deniedUntil) - now;

    TimeSpan DenialDelay(DateTimeOffset now) => TimeSpan.FromTicks(Math.Clamp(UntilDenialCheck(now).Ticks, 0, _reissueCheck.Ticks));

    async Task<bool> HasReplacementCertificate(CancellationToken cancellationToken)
    {
        var wait = UntilDenialCheck(_timeProvider.GetUtcNow());
        if (wait <= TimeSpan.Zero)
        {
            return false;
        }

        Task<string?>? probe = null;
        try
        {
            probe = GetSerialForProbe();
            return await probe.WaitAsync(wait, _timeProvider, cancellationToken) != _deniedSerial;
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            if (exception is TimeoutException && probe is not null)
            {
                // A later probe must be able to find a renewal without waiting for this lookup to finish.
                AbandonSerialProbe(probe);
                if (!probe.IsFaulted)
                {
                    return false;
                }
            }

            // A local lookup failure says nothing about the connection, which can still serve the other direction.
            if (!_loggedProbeFailure)
            {
                _loggedProbeFailure = true;
                logger.LinkFailed(bindingId, "certificate check", FederationErrorScrubber.Scrub(exception, Secrets()));
            }

            return false;
        }
    }

    void AbandonSerialProbe(Task<string?> probe)
    {
        lock (_serialLookupLock)
        {
            if (_serialLookup == probe)
            {
                _serialLookup = null;
                FederationLocalReads.ObserveLateFault(probe);
            }
        }
    }

    async Task<bool> ShouldReplaceConnection(bool retryingDeniedDial, CancellationToken cancellationToken)
    {
        var probe = _serialLookup;
        if (retryingDeniedDial)
        {
            // Retry over the serving connection even if the bounded probe did not finish.
            return probe is { IsCompletedSuccessfully: true } && await probe != _dialSerial;
        }

        if (probe is { IsCompleted: false })
        {
            return false;
        }

        probe = dialClients!.GetCurrentSerial();
        try
        {
            return await probe.WaitAsync(_reissueCheck, _timeProvider, cancellationToken) != _dialSerial;
        }
        catch (TimeoutException timeout) when (!ReferenceEquals(timeout, probe.Exception?.InnerException))
        {
            FederationLocalReads.ObserveLateFault(probe);
            cancellationToken.ThrowIfCancellationRequested();
            return false;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            FederationLocalReads.ObserveLateFault(probe);
            throw;
        }
    }

    Task<string?> GetSerialForProbe()
    {
        lock (_serialLookupLock)
        {
            if (_serialLookup is not { IsCompleted: false })
            {
                _serialLookup = dialClients!.GetCurrentSerial();
            }

            return _serialLookup;
        }
    }

    async Task<TimeSpan?> Forward(FederationBindingState binding, FederationEventSelector selector, Contracts.Federation.FederatedEventBatchResponse batch)
    {
        var events = batch.Events.OrderBy(_ => _.SequenceNumber).ToArray();
        _tail = batch.TailSequenceNumber;
        metrics.EventsPulled(bindingId, events.Length);

        var origin = batch.OriginEventStore;
        var guard = _guard ??= new ForwardedEventGuard(new EventStoreName(binding.TargetEventStore));
        var cursorBefore = _cursor;
        var appended = 0;
        foreach (var contractEvent in events)
        {
            var decision = guard.Evaluate(new EventStoreName(origin), contractEvent.SequenceNumber);
            if (decision != ForwardedEventDecision.Accept)
            {
                if (decision == ForwardedEventDecision.RejectOwnOrigin)
                {
                    logger.OwnOriginRejected(bindingId);
                    metrics.EventSkipped(bindingId, FederationSkipReasons.OwnOrigin);
                }
                else
                {
                    metrics.EventSkipped(bindingId, FederationSkipReasons.Duplicate);
                }

                continue;
            }

            if (!selector.Wants(contractEvent.EventType))
            {
                metrics.EventSkipped(bindingId, FederationSkipReasons.Filtered);
                continue;
            }

            var failure = await Append(binding, origin, contractEvent);
            if (failure is not null)
            {
                // The guard has already seen this event; rebuild it from what is really in the inbox so the retry is not mistaken for a duplicate.
                RebuildGuard(binding);
                metrics.EventsAppended(bindingId, appended);
                return Fail(failure, "append");
            }

            appended++;
            _lastForwarded = new FederationResumePoint(origin, contractEvent.SequenceNumber);
        }

        metrics.EventsAppended(bindingId, appended);

        // The cursor moves past everything pulled, including skipped events, so the same run is not requested again while this grain is active.
        // It is only durable through appended events: after a restart the skipped run is simply pulled again and skipped again.
        var next = Math.Max(batch.NextSequenceNumber, events.Length > 0 ? events[^1].SequenceNumber + 1 : 0);
        _cursor = Math.Max(_cursor, next);

        _backoff = TimeSpan.Zero;
        _lastDelivery = events.Length > 0 ? _timeProvider.GetUtcNow() : _lastDelivery;
        SetStatus(FederationBindingStates.Streaming, null);
        if (Dials)
        {
            status.RecordDialExchange(FederationDialDirection.Pull);
        }

        // A non-empty batch means there may be more: go again immediately. An empty batch that still moved the cursor
        // strictly forward while the producer has more behind it was a window of events the link does not want: keep draining.
        // Otherwise the link has caught up, or made no progress, and polls so it cannot spin.
        var drained = events.Length == 0 && _cursor > cursorBefore && _cursor <= _tail;
        return events.Length > 0 || drained ? TimeSpan.Zero : _timing.PollInterval;
    }

    async Task<string?> Append(FederationBindingState binding, string origin, ContractFederatedEvent contractEvent)
    {
        try
        {
            return await inbox.Append(binding, origin, ToEvent(contractEvent));
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return FederationErrorScrubber.Scrub(exception, Secrets());
        }
    }

    async Task Resume(FederationBindingState binding, CancellationToken cancellationToken)
    {
        var resumePoint = await FederationLocalReads.UntilCancelled(inbox.GetResumePoint(binding), cancellationToken);
        _lastForwarded = resumePoint;
        _cursor = resumePoint is null ? 0 : resumePoint.LastSourceSequenceNumber + 1;
        RebuildGuard(binding);
        _resumed = true;
        logger.Resumed(bindingId, _cursor);
    }

    void RebuildGuard(FederationBindingState binding)
    {
        _guard = new ForwardedEventGuard(new EventStoreName(binding.TargetEventStore));
        if (_lastForwarded is not null)
        {
            _guard.Evaluate(new EventStoreName(_lastForwarded.OriginEventStore), _lastForwarded.LastSourceSequenceNumber);
        }
    }

    TimeSpan Fail(string scrubbed, string kind)
    {
        _backoff = _timing.NextBackoff(_backoff);

        // An append failure is local: the session to the authority is fine.
        if (Dials && kind != "append")
        {
            status.RecordDialFailed(scrubbed);
        }

        metrics.Error(bindingId, kind);
        logger.LinkFailed(bindingId, kind, scrubbed);
        SetStatus(FederationBindingStates.Backoff, scrubbed);
        return _backoff;
    }

    void SetStatus(string state, string? error)
    {
        var lastSource = _cursor == 0 ? 0 : _cursor - 1;
        var current = new FederationBindingStatus(state, lastSource, _tail, _lastDelivery, error);
        status.SetBinding(bindingId, current);
        metrics.Lag(bindingId, current.Lag);
    }

    IEnumerable<string?> Secrets() => options.Value.Federation.Certificates.Values
        .SelectMany(_ => new[] { _.Path, _.PasswordPath })
        .Append(options.Value.Federation.CertificatePath)
        .Append(options.Value.Federation.CertificatePasswordPath);

    void UpdateServing(IFederationPullConnection connection, FederationBindingState binding, IEnumerable<string> eventTypes)
    {
        if (serveClient is null || _servedEventTypes?.SetEquals(eventTypes) is true)
        {
            return;
        }

        var snapshot = new HashSet<string>(eventTypes, StringComparer.Ordinal);
        serveClient.Start(connection, new()
        {
            Serve = true,
            ServeEventTypes = snapshot,
            EventStore = binding.TargetEventStore,
            Namespace = binding.TargetNamespace
        });
        _servedEventTypes = snapshot;
    }

    void StopServing()
    {
        if (_servedEventTypes is not null)
        {
            serveClient?.Stop();
            _servedEventTypes = null;
        }
    }

    void CloseConnection()
    {
        if (Dials)
        {
            status.RecordDialClosed();
        }

        StopServing();
        _connection?.Dispose();
        _connection = null;
    }
}
