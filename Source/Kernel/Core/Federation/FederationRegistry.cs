// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.EventSequences.Concurrency;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Federation;

/// <summary>
/// Represents an implementation of <see cref="IFederationRegistry"/> that folds the federation events in the system event log.
/// </summary>
/// <remarks>
/// Every read catches up from the last sequence number seen, so every silo converges on the same state. Mutations append
/// events to the system event log, which is the audit trail; the append path records the identity and causation.
/// </remarks>
/// <param name="storage">The <see cref="IStorage"/> to read the system event log from.</param>
/// <param name="grainFactory">The <see cref="IGrainFactory"/> to get the event log to append to.</param>
/// <param name="serializer">The <see cref="IEventSerializer"/> to deserialize events with.</param>
/// <param name="options">The <see cref="ChronicleOptions"/> holding the federation configuration.</param>
/// <param name="logger">The logger.</param>
[Singleton]
public class FederationRegistry(
    IStorage storage,
    IGrainFactory grainFactory,
    IEventSerializer serializer,
    IOptions<ChronicleOptions> options,
    ILogger<FederationRegistry> logger) : IFederationRegistry, IDisposable
{
    const int AppendAttempts = 3;

    static readonly EventType[] _eventTypes =
    [
        typeof(FederationPeerBound).GetEventType(),
        typeof(FederationPeerUnbound).GetEventType(),
        typeof(FederationGrantSet).GetEventType(),
        typeof(FederationLinkRevoked).GetEventType(),
        typeof(FederationDialConfigured).GetEventType()
    ];

    readonly SemaphoreSlim _lock = new(1, 1);
    readonly FederationHistory _history = new();
    EventSequenceNumber _tail = EventSequenceNumber.BeforeFirst;

    IEventSequenceStorage Events => storage.GetEventStore(EventStoreName.System)
        .GetNamespace(EventStoreNamespaceName.Default).GetEventSequence(EventSequenceId.Log);

    /// <inheritdoc/>
    public void Dispose()
    {
        _lock.Dispose();
        GC.SuppressFinalize(this);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<FederationBindingState>> GetBindings() =>
        await Read(history => WithDialBinding(history.Bindings, FederationDial.Effective(options.Value.Federation.Dial, history.Dial)));

    /// <inheritdoc/>
    public Task<FederationDialOptions?> GetToldDial() => Read(_ => _.Dial);

    /// <inheritdoc/>
    public async Task ConfigureDial(FederationDialOptions dial, bool restrictedToBinding)
    {
        Require(dial.EventStore, "an event store is required", reason => new InvalidFederationBinding(FederationDial.BindingId, reason));
        Require(dial.Namespace, "a namespace is required", reason => new InvalidFederationBinding(FederationDial.BindingId, reason));
        Require(dial.LogicalSource, "a logical source is required", reason => new InvalidFederationBinding(FederationDial.BindingId, reason));

        if (string.Equals(dial.EventStore, EventStoreName.System.Value, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidFederationBinding(FederationDial.BindingId, "the System event store cannot receive the events of a link");
        }

        await Mutate(FederationDial.BindingId, history => DecideDialConfiguration(history, dial, restrictedToBinding));
    }

    /// <inheritdoc/>
    public Task<IReadOnlyList<FederationGrantState>> GetGrants() => Read(_ => _.Grants);

    /// <inheritdoc/>
    public Task<IReadOnlyList<FederationGrantState>> FindActiveGrants(CertificatePin pin) =>
        Read<IReadOnlyList<FederationGrantState>>(history => [.. history.Grants.Where(_ => !_.Revoked && Matches(_.ClientPin, pin))]);

    /// <inheritdoc/>
    public async Task Bind(FederationBindingState binding)
    {
        var @event = ToBoundEvent(binding, FederationOrigin.Runtime);
        await Mutate(binding.Id, @event, history => EnsureInboxIsAvailable(binding, WithDialBinding(history.Bindings, FederationDial.Effective(options.Value.Federation.Dial, history.Dial))));
    }

    /// <inheritdoc/>
    public Task Unbind(string id) => Mutate(
        id,
        new FederationPeerUnbound(),
        history =>
        {
            if (!history.HasBinding(id))
            {
                throw new FederationBindingNotFound(id);
            }
        });

    /// <inheritdoc/>
    public async Task SetGrant(FederationGrantState grant)
    {
        var @event = ToGrantEvent(grant, FederationOrigin.Runtime);
        await Mutate(grant.Id, @event, _ => { });
    }

    /// <inheritdoc/>
    public Task Revoke(string id) => Mutate(
        id,
        new FederationLinkRevoked(),
        history =>
        {
            if (!history.HasGrant(id))
            {
                throw new FederationLinkNotFound(id);
            }
        });

    /// <inheritdoc/>
    public async Task BootstrapFromConfiguration()
    {
        var federation = options.Value.Federation;
        if (federation.Bindings.Count == 0 && federation.Grants.Count == 0)
        {
            return;
        }

        await _lock.WaitAsync();
        try
        {
            foreach (var (id, configured) in federation.Bindings)
            {
                try
                {
                    await BootstrapBinding(id, configured, federation.Dial);
                }
                catch (InvalidFederationBinding ex)
                {
                    logger.SkippingInvalidConfiguredBinding(id, ex.Message);
                }
            }

            foreach (var (id, configured) in federation.Grants)
            {
                try
                {
                    await BootstrapGrant(id, configured);
                }
                catch (InvalidFederationGrant ex)
                {
                    logger.SkippingInvalidConfiguredGrant(id, ex.Message);
                }
            }
        }
        finally
        {
            _lock.Release();
        }
    }

    static IReadOnlyList<FederationBindingState> WithDialBinding(IReadOnlyList<FederationBindingState> bindings, FederationDialOptions dialOptions)
    {
        var dial = FederationDial.Binding(dialOptions);
        return dial is null ? bindings : [.. bindings.Where(_ => _.Id != dial.Id), dial];
    }

    static bool SameAs(FederationDialOptions? told, FederationDialConfigured dial) =>
        told is not null &&
        told.EventStore == dial.EventStore &&
        told.Namespace == dial.Namespace &&
        told.LogicalSource == dial.LogicalSource &&
        told.Serve == dial.Serve &&
        told.ServeEventTypes.SequenceEqual(dial.ServeEventTypes);

    static void EnsureInboxIsAvailable(FederationBindingState binding, IReadOnlyList<FederationBindingState> bindings)
    {
        if (bindings.Any(other => other.Id != binding.Id && HasSameInbox(binding, other)))
        {
            throw new InvalidFederationBinding(
                binding.Id,
                $"another binding already writes to the inbox of logical source '{binding.LogicalSource}' in '{binding.TargetEventStore}/{binding.TargetNamespace}'");
        }
    }

    static bool HasSameInbox(FederationBindingState binding, FederationBindingState other) =>
        string.Equals(other.LogicalSource, binding.LogicalSource, StringComparison.Ordinal) &&
        string.Equals(other.TargetEventStore, binding.TargetEventStore, StringComparison.Ordinal) &&
        string.Equals(other.TargetNamespace, binding.TargetNamespace, StringComparison.OrdinalIgnoreCase);

    static bool Matches(string clientPin, CertificatePin pin)
    {
        try
        {
            return CertificatePin.Parse(clientPin).Equals(pin);
        }
        catch (FormatException)
        {
            return false;
        }
    }

    static string NormalizePin(string value, Func<string, Exception> invalid)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw invalid("a certificate pin is required");
        }

        try
        {
            return CertificatePin.Parse(value).ToString();
        }
        catch (FormatException)
        {
            throw invalid("a certificate pin must be 'sha256:<base64>' of a SHA-256 hash");
        }
    }

    static FederationPeerBound ToBoundEvent(FederationBindingState binding, string origin)
    {
        InvalidFederationBinding Invalid(string reason) => new(binding.Id, reason);

        if (string.IsNullOrWhiteSpace(binding.Id))
        {
            throw Invalid("an id is required");
        }

        Require(binding.LogicalSource, "a logical source is required", Invalid);
        Require(binding.ClientCertificate, "a client certificate name is required", Invalid);
        Require(binding.RemoteEventStore, "a remote event store is required", Invalid);
        Require(binding.RemoteNamespace, "a remote namespace is required", Invalid);
        Require(binding.TargetEventStore, "a target event store is required", Invalid);
        Require(binding.TargetNamespace, "a target namespace is required", Invalid);

        if (!Uri.TryCreate(binding.Endpoint, UriKind.Absolute, out var endpoint) || endpoint.Scheme != Uri.UriSchemeHttps)
        {
            throw Invalid("the endpoint must be an absolute https URI");
        }

        return new(
            binding.LogicalSource,
            binding.Endpoint,
            NormalizePin(binding.ServerPin, Invalid),
            binding.ClientCertificate,
            binding.RemoteEventStore,
            binding.RemoteNamespace,
            binding.TargetEventStore,
            binding.TargetNamespace,
            origin);
    }

    static FederationGrantSet ToGrantEvent(FederationGrantState grant, string origin)
    {
        InvalidFederationGrant Invalid(string reason) => new(grant.Id, reason);

        if (string.IsNullOrWhiteSpace(grant.Id))
        {
            throw Invalid("an id is required");
        }

        Require(grant.EventStore, "an event store is required", Invalid);
        if (string.Equals(grant.EventStore, EventStoreName.System.Value, StringComparison.OrdinalIgnoreCase))
        {
            throw Invalid("the System event store cannot be read over a link");
        }

        var namespaces = grant.Namespaces.ToArray();
        if (namespaces.Length == 0 || namespaces.Any(string.IsNullOrWhiteSpace))
        {
            throw Invalid("at least one namespace is required and none may be empty");
        }

        var eventTypes = grant.AllPublic ? [] : grant.EventTypes.ToArray();
        if (!grant.AllPublic && (eventTypes.Length == 0 || eventTypes.Any(string.IsNullOrWhiteSpace)))
        {
            throw Invalid("a grant that is not for all public event types needs at least one event type and none may be empty");
        }

        var protectedEventTypes = FederationLists.Normalize(grant.ProtectedEventTypes);
        if (!grant.AllPublic && protectedEventTypes.Except(eventTypes, StringComparer.Ordinal).Any())
        {
            throw Invalid("an event type that may carry protected values must also be a granted event type");
        }

        return new(
            NormalizePin(grant.ClientPin, Invalid),
            grant.EventStore,
            namespaces,
            grant.AllPublic,
            eventTypes,
            origin,
            FederationLists.Normalize(grant.Audiences),
            protectedEventTypes);
    }

    static void Require(string value, string reason, Func<string, Exception> invalid)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw invalid(reason);
        }
    }

    static FederationGrantSet ConfiguredGrant(string id, FederationGrantConfiguration configured)
    {
        var state = new FederationGrantState(
            id,
            configured.ClientPin,
            configured.EventStore,
            [.. configured.Namespaces],
            configured.AllPublic,
            [.. configured.EventTypes],
            false,
            FederationOrigin.Configuration,
            FederationLists.Normalize(configured.Audiences),
            FederationLists.Normalize(configured.ProtectedEventTypes));
        return ToGrantEvent(state, FederationOrigin.Configuration);
    }

    static Identity ActingIdentity()
    {
        // Match the object append overload's audit attribution when using the scoped overload.
        if (RequestContext.Get(WellKnownKeys.UserIdentity) is not string subject)
        {
            return Identity.System;
        }

        if (string.IsNullOrWhiteSpace(subject))
        {
            throw new Sequences.AuthenticatedUserHasNoSubject();
        }

        var name = RequestContext.Get(WellKnownKeys.UserName) as string;
        var preferredName = RequestContext.Get(WellKnownKeys.UserPreferredUserName) as string;
        return new(subject, string.IsNullOrWhiteSpace(name) ? subject : name, string.IsNullOrWhiteSpace(preferredName) ? subject : preferredName);
    }

    FederationDialConfigured? DecideDialConfiguration(FederationHistory history, FederationDialOptions dial, bool restrictedToBinding)
    {
        // A retry must honor a first binding appended by another silo.
        var configured = options.Value.Federation.Dial;
        var bound = configured.Enabled ? configured : history.Dial;
        var sameBinding = bound is not null &&
            string.Equals(bound.EventStore, dial.EventStore, StringComparison.Ordinal) &&
            string.Equals(bound.Namespace, dial.Namespace, StringComparison.OrdinalIgnoreCase);
        if (restrictedToBinding && bound is not null && !sameBinding)
        {
            throw new InvalidFederationBinding(
                FederationDial.BindingId,
                "the dial is already bound; an application can only adjust the logical source and serving for the event store and namespace it is bound to, and moving it needs an administrator");
        }

        var @namespace = sameBinding ? bound!.Namespace : dial.Namespace;
        var @event = new FederationDialConfigured(dial.EventStore, @namespace, dial.LogicalSource, dial.Serve, [.. dial.ServeEventTypes]);
        if (configured.Enabled || SameAs(history.Dial, @event))
        {
            return null;
        }

        EnsureInboxIsAvailable(FederationDial.Binding(dial)!, history.Bindings);
        return @event;
    }

    async Task<TResult> Read<TResult>(Func<FederationHistory, TResult> select)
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

    Task Mutate(string id, object @event, Action<FederationHistory> validateAgainstState) =>
        Mutate(id, history =>
        {
            validateAgainstState(history);
            return @event;
        });

    async Task Mutate(string id, Func<FederationHistory, object?> decide)
    {
        await _lock.WaitAsync();
        try
        {
            await MutateLocked(id, decide);
        }
        finally
        {
            _lock.Release();
        }
    }

    async Task BootstrapBinding(string id, FederationBindingConfiguration configured, FederationDialOptions dial)
    {
        if (await MutateLocked(id, history =>
        {
            if (history.HasBindingHistory(id))
            {
                return null;
            }

            var state = new FederationBindingState(
                id,
                configured.LogicalSource,
                configured.Endpoint,
                configured.ServerPin,
                configured.ClientCertificate,
                configured.RemoteEventStore,
                configured.RemoteNamespace,
                configured.TargetEventStore,
                configured.TargetNamespace,
                FederationOrigin.Configuration);
            var @event = ToBoundEvent(state, FederationOrigin.Configuration);
            EnsureInboxIsAvailable(state, WithDialBinding(history.Bindings, FederationDial.Effective(dial, history.Dial)));
            return @event;
        }))
        {
            logger.BootstrappedBinding(id);
        }
    }

    async Task BootstrapGrant(string id, FederationGrantConfiguration configured)
    {
        if (await MutateLocked(id, history => history.HasGrantHistory(id) ? null : ConfiguredGrant(id, configured)))
        {
            logger.BootstrappedGrant(id);
        }
    }

    async Task<bool> MutateLocked(string id, Func<FederationHistory, object?> decide)
    {
        var correlationId = CorrelationId.New();
        for (var attempt = 1; ; attempt++)
        {
            await CatchUp();
            var @event = decide(_history);
            if (@event is null)
            {
                return false;
            }

            var result = await Append(id, @event, correlationId);
            if (result.IsSuccess)
            {
                return true;
            }

            if (!result.HasConcurrencyViolations || attempt == AppendAttempts)
            {
                throw new FederationEventAppendFailed(id, @event.GetType());
            }
        }
    }

    Task<AppendResult> Append(string id, object @event, CorrelationId correlationId)
    {
        // Inbox ownership can change under another binding id; scope to the registry, not just this id.
        var scope = new ConcurrencyScope(_tail, false, null, null, null, _eventTypes);
        return grainFactory.GetEventLog().Append(
            EventSourceType.Default,
            id,
            EventStreamType.All,
            EventStreamId.Default,
            @event.GetType().GetEventType(),
            serializer.Serialize(@event),
            correlationId,
            [],
            ActingIdentity(),
            [],
            scope);
    }

    async Task CatchUp()
    {
        var tail = await Events.GetTailSequenceNumber(_eventTypes);
        if (!tail.IsActualValue || (!_tail.IsBeforeFirst && tail <= _tail))
        {
            return;
        }

        var from = _tail.IsBeforeFirst ? EventSequenceNumber.First : _tail.Next();
        using var cursor = await Events.GetRange(from, tail, eventTypes: _eventTypes);
        while (await cursor.MoveNext())
        {
            foreach (var @event in cursor.Current)
            {
                _history.Apply(@event.Context.EventSourceId.Value, serializer.Deserialize(@event));
            }
        }

        _tail = tail;
    }
}
