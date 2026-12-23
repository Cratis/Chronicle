// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Events.Constraints;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.EventSequences.Concurrency;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.EventTypes;
using Cratis.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Federation;

/// <summary>
/// Represents an implementation of <see cref="IFederationCertificateRegistry"/> that folds the enrollment and certificate events in the system event log.
/// </summary>
/// <remarks>
/// Every read catches up from the last sequence number seen, so every silo converges on the same state. Mutations
/// of authority state are serialized by the <see cref="IFederationAuthority"/> grain. Pending keys and installs are
/// reconciled in event-log order.
/// </remarks>
/// <param name="storage">The <see cref="IStorage"/> to read the system event log from.</param>
/// <param name="grainFactory">The <see cref="IGrainFactory"/> to get the event log to append to.</param>
/// <param name="serializer">The <see cref="IEventSerializer"/> to deserialize events with.</param>
/// <param name="logger">The logger.</param>
/// <param name="timeProvider">The time provider.</param>
[Singleton]
public partial class FederationCertificateRegistry(
    IStorage storage,
    IGrainFactory grainFactory,
    IEventSerializer serializer,
    ILogger<FederationCertificateRegistry> logger,
    TimeProvider? timeProvider = null) : IFederationCertificateRegistry, IDisposable
{
    const string RedemptionConstraintName = "FederationEnrollmentRedeemedOnce";

    static readonly EventType[] _identityEventTypes =
    [
        typeof(FederationIdentityInstalled).GetEventType(),
        typeof(FederationPendingKeyStaged).GetEventType(),
        typeof(FederationPendingKeyCleared).GetEventType()
    ];

    static readonly EventType[] _eventTypes =
    [
        typeof(FederationAuthorityCreated).GetEventType(),
        typeof(FederationEnrollmentCreated).GetEventType(),
        typeof(FederationEnrollmentRevoked).GetEventType(),
        typeof(FederationEnrollmentRedeemed).GetEventType(),
        typeof(FederationCertificateIssued).GetEventType(),
        typeof(FederationCertificateRevoked).GetEventType(),
        .. _identityEventTypes,
        typeof(FederationPolicySet).GetEventType(),
        typeof(FederationPolicySuspended).GetEventType(),
        typeof(FederationPolicyResumed).GetEventType(),
        typeof(FederationPolicyRevoked).GetEventType(),
        typeof(FederationPolicyDirectionRevoked).GetEventType()
    ];

    readonly SemaphoreSlim _lock = new(1, 1);
    readonly FederationCertificateHistory _history = new();
    readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;
    EventSequenceNumber _identityTail = EventSequenceNumber.BeforeFirst;
    FederationPendingKeyStaged? _localPending;
    string? _locallyClearedStaging;
    EventSequenceNumber _next = EventSequenceNumber.First;
    volatile bool _redemptionConstraintSaved;

    IEventSequenceStorage Events => storage.GetEventStore(EventStoreName.System)
        .GetNamespace(EventStoreNamespaceName.Default).GetEventSequence(EventSequenceId.Log);

    FederationPendingKeyStaged? PendingKey => _history.PendingKey is { } committed && committed.StagingId != _locallyClearedStaging
        ? committed
        : _localPending;

    /// <inheritdoc/>
    public void Dispose()
    {
        _lock.Dispose();
        GC.SuppressFinalize(this);
    }

    /// <inheritdoc/>
    public Task<IReadOnlyList<FederationEnrollmentState>> GetEnrollments() => Read(_ => _.Enrollments);

    /// <inheritdoc/>
    public Task<FederationEnrollmentState?> FindEnrollment(string id) => Read(_ => _.FindEnrollment(id));

    /// <inheritdoc/>
    public Task<IReadOnlyList<FederationIssuedCertificateState>> GetIssuedCertificates() => Read(_ => _.Certificates);

    /// <inheritdoc/>
    public Task<FederationIssuedCertificateState?> FindIssuedCertificate(string serial) => Read(_ => _.FindCertificate(serial));

    /// <inheritdoc/>
    public Task<IReadOnlyList<FederationPolicyState>> GetPolicies() => Read(_ => _.Policies);

    /// <inheritdoc/>
    public Task<FederationPolicyState?> FindPolicy(string subject) => Read(_ => _.FindPolicy(subject));

    /// <inheritdoc/>
    public Task<FederationAuthorityCreated?> GetAuthority() => Read(_ => _.Authority);

    /// <inheritdoc/>
    public Task<FederationIdentityInstalled?> GetInstalledIdentity() => Read(_ => _.Identity);

    /// <inheritdoc/>
    public Task<FederationPendingKeyStaged?> GetPendingKey() => Read(_ => PendingKey);

    /// <inheritdoc/>
    public async Task Append(string eventSourceId, object @event)
    {
        if (@event is FederationPendingKeyStaged or FederationPendingKeyCleared)
        {
            if (!await AppendPendingEvent(eventSourceId, @event))
            {
                await ApplyLocally(@event);
                PendingKeyKeptOnThisSilo(logger);
            }

            return;
        }

        if (@event is FederationIdentityInstalled installed)
        {
            await AppendIdentity(eventSourceId, installed);
            return;
        }

        var result = await grainFactory.GetEventLog().Append(eventSourceId, @event);
        if (!result.IsSuccess)
        {
            throw new FederationEventAppendFailed(eventSourceId, @event.GetType());
        }
    }

    /// <inheritdoc/>
    public async Task<bool> ClaimRedemption(string enrollmentId, string serial)
    {
        await EnsureRedemptionConstraint();
        var result = await grainFactory.GetEventLog().Append(enrollmentId, new FederationEnrollmentRedeemed(serial));
        if (result.IsSuccess)
        {
            return true;
        }

        if (result.HasConstraintViolations)
        {
            return false;
        }

        throw new FederationEventAppendFailed(enrollmentId, typeof(FederationEnrollmentRedeemed));
    }

    [LoggerMessage(LogLevel.Warning, "The federation pending-key update could not be appended; applying it only on this silo")]
    static partial void PendingKeyKeptOnThisSilo(ILogger logger);

    async Task AppendIdentity(string eventSourceId, FederationIdentityInstalled installed)
    {
        await _lock.WaitAsync();
        AppendResult result;
        try
        {
            await CatchUp();

            // Only the current owner can install. The caller reads back the committed identity to check for success.
            if (installed.StagingId is not null && PendingKey?.StagingId != installed.StagingId)
            {
                return;
            }

            if (installed.StagingId is not null && _history.PendingKey?.StagingId != installed.StagingId)
            {
                // A silo-only staging needs a legacy install. Fence it against intervening writes in either slot.
                var scope = new ConcurrencyScope(_identityTail, EventSourceId: false, null, null, null, _identityEventTypes);
                result = await AppendSerializedEvent(eventSourceId, installed with { StagingId = null }, typeof(FederationIdentityInstalled).GetEventType(), scope);
                if (result.HasConcurrencyViolations)
                {
                    await CatchUp();
                    return;
                }
            }
            else
            {
                // During a rolling upgrade an old log owner drops StagingId, so that install folds as legacy and clears pending.
                result = await grainFactory.GetEventLog().Append(eventSourceId, installed);
            }
        }
        catch (Exception)
        {
            // Do not keep the original exception, which may quote the wrapped key or certificate.
            throw new FederationEventAppendFailed(eventSourceId, typeof(FederationIdentityInstalled));
        }
        finally
        {
            _lock.Release();
        }

        if (!result.IsSuccess)
        {
            throw new FederationEventAppendFailed(eventSourceId, typeof(FederationIdentityInstalled));
        }
    }

    async Task<bool> AppendPendingEvent(string eventSourceId, object @event)
    {
        // When the log owner starts accepting the new types, reconcile a previous local clear before committing a replacement.
        if (@event is FederationPendingKeyStaged &&
            await Read(_ => _locallyClearedStaging) is { } cleared &&
            !await TryAppendPendingEvent(eventSourceId, new FederationPendingKeyCleared(cleared)))
        {
            return false;
        }

        return await TryAppendPendingEvent(eventSourceId, @event);
    }

    async Task<bool> TryAppendPendingEvent(string eventSourceId, object @event)
    {
        // An older log owner can append via the existing JSON contract once the schemas are registered,
        // without deserializing a CLR object that its Orleans codec does not recognize as an event.
        var eventType = @event.GetType().GetEventType();
        var unknownType = new UnknownEventType(EventStoreName.System, eventType.Id).Message;
        var missingSchema = new MissingEventSchemaForEventType(EventStoreName.System, eventType.Id, eventType.Generation).Message;
        AppendResult result;
        try
        {
            result = await AppendSerializedEvent(eventSourceId, @event, eventType, ConcurrencyScope.None);
        }
        catch (UnknownEventType ex) when (ex.Message == unknownType)
        {
            return false;
        }
        catch (MissingEventSchemaForEventType ex) when (ex.Message == missingSchema)
        {
            return false;
        }
        catch (Exception)
        {
            throw new FederationEventAppendFailed(eventSourceId, @event.GetType());
        }

        if (result.IsSuccess)
        {
            return true;
        }

        if (!result.HasConstraintViolations && !result.HasConcurrencyViolations && result.Errors.ToArray() is [{ Value: var error }] &&
            (error == unknownType || error == missingSchema))
        {
            return false;
        }

        // Append errors and constraint details can contain event content. Do not forward them for these events.
        throw new FederationEventAppendFailed(eventSourceId, @event.GetType());
    }

    Task<AppendResult> AppendSerializedEvent(string eventSourceId, object @event, EventType eventType, ConcurrencyScope scope) =>
        grainFactory.GetEventLog().Append(
            EventSourceType.Default,
            eventSourceId,
            EventStreamType.All,
            EventStreamId.Default,
            eventType,
            serializer.Serialize(@event),
            CorrelationId.New(),
            [],
            Identity.System,
            [],
            scope);

    async Task ApplyLocally(object @event)
    {
        await _lock.WaitAsync();
        try
        {
            await CatchUp();
            switch (@event)
            {
                case FederationPendingKeyStaged staged when PendingKey is null && staged.IdentitySerial == _history.Identity?.Serial:
                    _localPending = staged;
                    break;
                case FederationPendingKeyCleared cleared when cleared.StagingId == PendingKey?.StagingId:
                    _localPending = null;
                    if (_history.PendingKey?.StagingId == cleared.StagingId)
                    {
                        _locallyClearedStaging = cleared.StagingId;
                    }

                    break;
            }
        }
        finally
        {
            _lock.Release();
        }
    }

    async Task EnsureRedemptionConstraint()
    {
        if (_redemptionConstraintSaved)
        {
            return;
        }

        // At most one redemption event per enrollment: the guarantee lives in the event log, not in how this silo happens to serialize requests.
        await storage.GetEventStore(EventStoreName.System).Constraints.SaveDefinition(
            new UniqueEventTypeConstraintDefinition(RedemptionConstraintName, [typeof(FederationEnrollmentRedeemed).GetEventType().Id]));
        _redemptionConstraintSaved = true;
    }

    async Task<TResult> Read<TResult>(Func<FederationCertificateHistory, TResult> select)
    {
        await _lock.WaitAsync();
        try
        {
            await CatchUp();
            return select(_history);
        }
        finally
        {
            _lock.Release();
        }
    }

    async Task CatchUp()
    {
        var tail = await FederationLocalReads.Within(Events.GetTailSequenceNumber(_eventTypes), _timeProvider);
        if (!tail.IsActualValue || tail < _next)
        {
            return;
        }

        await foreach (var batch in FederationLocalReads.ReadBatches(
            cancellation => Events.GetRange(_next, tail, eventTypes: _eventTypes, cancellationToken: cancellation), FederationConsumerTiming.LocalReadTimeout, _timeProvider))
        {
            foreach (var @event in batch)
            {
                var content = serializer.Deserialize(@event);
                _history.Apply(@event.Context.EventSourceId.Value, content);
                if (_identityEventTypes.Contains(@event.Context.EventType))
                {
                    _identityTail = @event.Context.SequenceNumber;
                }

                ReconcileLocalPending(content);
                _next = @event.Context.SequenceNumber.Next();
            }
        }

        _next = tail.Next();
    }

    void ReconcileLocalPending(object content)
    {
        // A committed staging takes precedence over any provisional one. Never feed provisional updates into the replay fold.
        var hasCommittedWinner = _history.PendingKey is { } committed && committed.StagingId != _locallyClearedStaging;
        var localIdentityChanged = _localPending?.IdentitySerial != _history.Identity?.Serial;
        var localStagingCleared = content is FederationPendingKeyCleared cleared && cleared.StagingId == _localPending?.StagingId;
        if (hasCommittedWinner || localIdentityChanged || localStagingCleared || content is FederationIdentityInstalled { StagingId: null })
        {
            _localPending = null;
        }

        if (_history.PendingKey?.StagingId != _locallyClearedStaging)
        {
            _locallyClearedStaging = null;
        }
    }
}
