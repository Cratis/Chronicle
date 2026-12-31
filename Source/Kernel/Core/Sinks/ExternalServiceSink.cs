// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Reactive.Linq;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.ExternalServices;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.ReadModels;
using Cratis.Chronicle.Storage.Sinks;
using Cratis.Monads;

namespace Cratis.Chronicle.Sinks;

/// <summary>
/// Represents an <see cref="ISink"/> that stores a read model or reducer state in an external HTTP or gRPC service. The external
/// service is the storage: nothing is materialized in Chronicle, and the state is in the shape the service expects.
/// </summary>
/// <remarks>
/// <para>
/// The previous state of an instance is read back from the service through the read operation. Before a write, the computed state is compared
/// with the state read back - the properties of the read model only, normalized - and nothing is written when they are equal. That ends an
/// echo: a change the service shows to a capture, which comes back as an event, finds the state already in place.
/// </para>
/// <para>
/// Every call carries an idempotency key built from the store, namespace, observer, key and input position, so the same write has the same
/// key when it is redelivered or sent again by a replay, and the correlation id of the event that caused it.
/// </para>
/// <para>
/// Listing and observing the instances is not supported; the service is where they are listed.
/// </para>
/// </remarks>
/// <param name="eventStore">The <see cref="EventStoreName"/> the sink belongs to.</param>
/// <param name="namespace">The <see cref="EventStoreNamespaceName"/> the sink belongs to.</param>
/// <param name="definition">The <see cref="ReadModelDefinition"/> of the target.</param>
/// <param name="configuration">The <see cref="ExternalServiceSinkConfiguration"/>.</param>
/// <param name="transports">The <see cref="IExternalServiceTransports"/> reaching the service.</param>
/// <param name="expandoObjectConverter">The <see cref="IExpandoObjectConverter"/>.</param>
/// <param name="breaker">The <see cref="ExternalServiceEchoBreaker"/> ending a loop of writes and captures that does not converge.</param>
public class ExternalServiceSink(
    EventStoreName eventStore,
    EventStoreNamespaceName @namespace,
    ReadModelDefinition definition,
    ExternalServiceSinkConfiguration configuration,
    IExternalServiceTransports transports,
    IExpandoObjectConverter expandoObjectConverter,
    ExternalServiceEchoBreaker breaker) : ISink
{
    static readonly TimeSpan _definitionLifetime = TimeSpan.FromSeconds(30);

    readonly Dictionary<string, (IExternalServiceTransport Transport, DateTimeOffset Created)> _transports = [];
    bool _replaying;

    /// <inheritdoc/>
    public SinkTypeId TypeId => WellKnownSinkTypes.ExternalService;

    /// <inheritdoc/>
    /// <remarks>A redelivered step has the same idempotency key, and finds the state already in place when it is read back.</remarks>
    public Task<bool> CanGuaranteeExactlyOnceWrites(ExactlyOnceWrite write) => Task.FromResult(true);

    /// <inheritdoc/>
    public async Task<ExpandoObject?> FindOrDefault(Key key)
    {
        // A replay folds from empty state: what the service holds is not input to it.
        if (_replaying) return null;
        return await FindInPrimaryOrDefault(key);
    }

    /// <inheritdoc/>
    public async Task<ExpandoObject?> FindInPrimaryOrDefault(Key key)
    {
        var state = await ReadBack(key);
        if (state is null) return null;

        var schema = definition.GetTargetSchema();
        ExternalServiceDates.RemoveTimeZones(state, schema);
        return expandoObjectConverter.ToExpandoObject(state, schema);
    }

    /// <inheritdoc/>
    public Task<Option<Key>> TryFindRootKeyByChildValue(PropertyPath childPropertyPath, object childValue) => Task.FromResult(Option<Key>.None());

    /// <inheritdoc/>
    public Task<IEnumerable<FailedPartition>> ApplyChanges(Key key, IChangeset<AppendedEvent, ExpandoObject> changeset, EventSequenceNumber eventSequenceNumber) =>
        ApplyChanges(key, changeset, eventSequenceNumber, SinkWriteMode.Always);

    /// <inheritdoc/>
    public async Task<IEnumerable<FailedPartition>> ApplyChanges(Key key, IChangeset<AppendedEvent, ExpandoObject> changeset, EventSequenceNumber eventSequenceNumber, SinkWriteMode mode)
    {
        var instance = ExternalServiceKey.From(key);
        var keyText = instance.Text;
        var source = changeset.Incoming;

        try
        {
            if (changeset.HasBeenRemoved())
            {
                return await Remove(key, instance, eventSequenceNumber, source.Context.CorrelationId.ToString());
            }

            if (!changeset.HasChanges) return [];

            var schema = definition.GetTargetSchema();
            var content = ReleasedClientValues.FormatReadModelDates(
                expandoObjectConverter.ToJsonObject(changeset.CurrentState.WithoutBookkeeping(schema), schema), schema);

            // The services are written in the order they are declared, so a resource is there before what depends on it.
            foreach (var (target, index) in configuration.Targets.Select((target, index) => (target, index)))
            {
                var call = CallFor(instance, eventSequenceNumber, source.Context.CorrelationId.ToString(), index);
                var transport = await Transport(target.Service);

                // Nothing is written when the service already holds this state; that is also what ends an echo.
                var current = await transport.Read(target.Read!, instance, call, CancellationToken.None);
                if (current is not null)
                {
                    ExternalServiceDates.RemoveTimeZones(current, schema);
                    if (ExternalServiceState.AreEquivalent(content, current)) continue;
                }

                if (!breaker.TryRecordWrite(target.Service.Value, keyText, source.Context.Causation, $"{eventStore}/{@namespace}"))
                {
                    return [Failed(key, eventSequenceNumber, $"The writes to '{target.Service}' for '{keyText}' keep coming back as captured changes, so the partition is parked by the circuit breaker.")];
                }

                await transport.Upsert(target.Upsert, instance, content, call, CancellationToken.None, current);
            }

            return [];
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return [Failed(key, eventSequenceNumber, ex.Message)];
        }
    }

    /// <inheritdoc/>
    public Task BeginBulk() => Task.CompletedTask;

    /// <inheritdoc/>
    public Task<IEnumerable<FailedPartition>> EndBulk() => Task.FromResult<IEnumerable<FailedPartition>>([]);

    /// <inheritdoc/>
    public Task BeginReplay(ReplayContext context) => EnterReplay();

    /// <inheritdoc/>
    public Task ResumeReplay(ReplayContext context) => EnterReplay();

    /// <inheritdoc/>
    public Task<IEnumerable<FailedPartition>> EndReplay(ReplayContext context)
    {
        _replaying = false;
        return Task.FromResult<IEnumerable<FailedPartition>>([]);
    }

    /// <inheritdoc/>
    public Task LeaveReplay()
    {
        _replaying = false;
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task Remove(ReadModelContainerName containerName) => Task.CompletedTask;

    /// <inheritdoc/>
    public Task PrepareInitialRun() => Task.CompletedTask;

    /// <inheritdoc/>
    public Task EnsureIndexes() => Task.CompletedTask;

    /// <inheritdoc/>
    public Task<ReadModelInstances> GetInstances(ReadModelContainerName? occurrence = null, int skip = 0, int take = 50) =>
        throw new NotSupportedException(NotListableMessage());

    /// <inheritdoc/>
    public IObservable<IEnumerable<ExpandoObject>> ObserveInstances(ReadModelContainerName? occurrence = null, int skip = 0, int take = 50) =>
        Observable.Throw<IEnumerable<ExpandoObject>>(new NotSupportedException(NotListableMessage()));

    static FailedPartition Failed(Key key, EventSequenceNumber sequenceNumber, string reason) => new(key, sequenceNumber) { Reason = reason };

    string NotListableMessage() => $"The instances of '{definition.Identifier}' are stored in the external service '{configuration.Service}' and cannot be listed or observed through Chronicle.";

    async Task EnterReplay()
    {
        if (configuration.Replay == ExternalServiceReplay.Derived)
        {
            var services = new List<ExternalServiceDefinition>();
            foreach (var target in configuration.Targets) services.Add(await transports.Find(eventStore, target.Service));
            if (!configuration.IsReplayableAgainst(services))
            {
                var offending = configuration.NonIdempotentWrites(services)[0];
                throw new InvalidOperationException($"The state of '{definition.Identifier}' is stored in the external service '{configuration.Service}', and the operation '{offending.Operation}' of '{offending.Service}' is not idempotent, so it cannot be replayed.");
            }
        }
        else if (!configuration.IsReplayable)
        {
            throw new InvalidOperationException($"The state of '{definition.Identifier}' is stored in the external service '{configuration.Service}' with replay set to None, so it cannot be replayed.");
        }

        _replaying = true;
    }

    ExternalServiceCall CallFor(ExternalServiceKey instance, EventSequenceNumber eventSequenceNumber, string correlationId, int index)
    {
        // The first service keeps the identity it always had; each further service has its own, so the services never share a key.
        var observer = index == 0 ? ObserverName() : $"{ObserverName()}/{configuration.Targets[index].Service}";
        return new(eventStore, PublicationIdentity.For(eventStore.Value, @namespace.Value, observer, instance.Text, eventSequenceNumber.Value.ToString()), correlationId, @namespace);
    }

    async Task<IEnumerable<FailedPartition>> Remove(Key key, ExternalServiceKey instance, EventSequenceNumber eventSequenceNumber, string correlationId)
    {
        var refused = configuration.Targets.FirstOrDefault(_ => string.IsNullOrWhiteSpace(_.Remove));
        if (refused is not null)
        {
            return [Failed(key, eventSequenceNumber, $"Removal is refused: the sink for '{refused.Service}' has no remove operation.")];
        }

        // The last service goes first, so what depends on another resource is gone before the resource it depends on.
        for (var index = configuration.Targets.Count - 1; index >= 0; index--)
        {
            var target = configuration.Targets[index];
            var transport = await Transport(target.Service);
            await transport.Remove(target.Remove!, instance, CallFor(instance, eventSequenceNumber, correlationId, index), CancellationToken.None);
        }

        return [];
    }

    async Task<JsonObject?> ReadBack(Key key)
    {
        var target = configuration.Targets[0];
        var transport = await Transport(target.Service);
        var call = new ExternalServiceCall(eventStore, string.Empty, string.Empty, @namespace);
        return await transport.Read(target.Read!, ExternalServiceKey.From(key), call, CancellationToken.None);
    }

    async Task<IExternalServiceTransport> Transport(ExternalServiceName name)
    {
        var now = DateTimeOffset.UtcNow;
        if (_transports.TryGetValue(name.Value, out var cached) && now - cached.Created < _definitionLifetime) return cached.Transport;

        var service = await transports.Find(eventStore, name);
        ExternalServiceSinkValidator.EnsureAgainst(definition, service, configuration.Targets.First(_ => _.Service == name));
        var transport = transports.Create(eventStore, service);
        _transports[name.Value] = (transport, now);
        return transport;
    }

    string ObserverName() => $"{definition.ObserverType}/{definition.ObserverIdentifier}/{definition.Identifier}";
}
