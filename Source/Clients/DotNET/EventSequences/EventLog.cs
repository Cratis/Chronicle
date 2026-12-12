// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Chronicle.Auditing;
using Cratis.Chronicle.Branches;
using Cratis.Chronicle.Connections;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Events.Constraints;
using Cratis.Chronicle.EventSequences.Concurrency;
using Cratis.Chronicle.EventSources;
using Cratis.Chronicle.Identities;
using Cratis.Chronicle.Reactors.SideEffects;
using Cratis.Chronicle.Transactions;

namespace Cratis.Chronicle.EventSequences;

/// <summary>
/// Represents an implementation of <see cref="IEventLog"/>.
/// </summary>
/// <remarks>
/// Initializes a new instance of the <see cref="EventLog"/> class.
/// </remarks>
/// <param name="eventStoreName">Name of the event store.</param>
/// <param name="namespace"><see cref="EventStoreNamespaceName"/> the sequence is for.</param>
/// <param name="connection"><see cref="IChronicleConnection"/> for getting connections.</param>
/// <param name="eventTypes">Known <see cref="IEventTypes"/>.</param>
/// <param name="constraints">Known <see cref="IConstraints"/>.</param>
/// <param name="eventSerializer">The <see cref="IEventSerializer"/> for serializing events.</param>
/// <param name="correlationIdAccessor"><see cref="ICorrelationIdAccessor"/> for getting correlation.</param>
/// <param name="concurrencyScopeStrategies"><see cref="IConcurrencyScopeStrategies"/> for managing concurrency scopes.</param>
/// <param name="causationManager"><see cref="ICausationManager"/> for getting causation.</param>
/// <param name="unitOfWorkManager"><see cref="IUnitOfWorkManager"/> for working with the unit of work.</param>
/// <param name="identityProvider"><see cref="IIdentityProvider"/> for resolving identity for operations.</param>
/// <param name="jsonSerializerOptions">JSON serializer options to use.</param>
/// <param name="sideEffectHandlers">Optional handlers used to recognize synchronous reactor return types.</param>
/// <param name="eventSources">Optional <see cref="IEventSources"/> for appending through event source definitions.</param>
/// <param name="telemetry">Optional event source id tracing configuration.</param>
/// <param name="tagResolver">Optional <see cref="EventTagResolver"/> resolving the named tags of every appended event.</param>
public class EventLog(
     EventStoreName eventStoreName,
     EventStoreNamespaceName @namespace,
     IChronicleConnection connection,
     IEventTypes eventTypes,
     IConstraints constraints,
     IEventSerializer eventSerializer,
     ICorrelationIdAccessor correlationIdAccessor,
     IConcurrencyScopeStrategies concurrencyScopeStrategies,
     ICausationManager causationManager,
     IUnitOfWorkManager unitOfWorkManager,
     IIdentityProvider identityProvider,
     JsonSerializerOptions jsonSerializerOptions,
     IReactorSideEffectHandlers? sideEffectHandlers = null,
     IEventSources? eventSources = null,
     ChronicleTelemetryOptions? telemetry = null,
     EventTagResolver? tagResolver = null) : EventSequence(
        eventStoreName,
        @namespace,
        EventSequenceId.Log,
        connection,
        eventTypes,
        constraints,
        eventSerializer,
        correlationIdAccessor,
        concurrencyScopeStrategies,
        causationManager,
        unitOfWorkManager,
        identityProvider,
        jsonSerializerOptions,
        sideEffectHandlers: sideEffectHandlers,
        eventSources: eventSources,
        telemetry: telemetry,
        tagResolver: tagResolver), IEventLog
{
    /// <summary>
    /// Gets or sets the <see cref="IBranches"/> of the event store the event log belongs to.
    /// </summary>
    internal IBranches? Branches { get; set; }

    /// <inheritdoc/>
    public Task<IBranch> Branch(BranchName name, BranchId id, BranchLease lease, IEnumerable<string>? tags = default, CancellationToken cancellationToken = default) =>
        (Branches ?? throw new BranchesNotSupported(GetType())).Start(name, id, lease, tags, cancellationToken);
}
