// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Projections;
using Cratis.Chronicle.Projections.Engine.Pipelines;
using Cratis.Chronicle.Registrations;
using Cratis.Chronicle.Registrations.Telemetry;
using Cratis.Chronicle.Sinks;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Namespaces;
using Cratis.Chronicle.Storage.Sinks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Orleans.Providers;

namespace Cratis.Chronicle.ReadModels;

/// <summary>
/// Represents an implementation of <see cref="IReadModelsManager"/>.
/// </summary>
/// <param name="projectionPipelines"><see cref="IProjectionPipelineManager"/> for evicting pipelines left bound to a read model's former definition.</param>
/// <param name="storage">The authoritative definition and sink storage.</param>
/// <param name="provenance">The database provenance coordinator.</param>
/// <param name="sinkConfigurations">The <see cref="ISinkConfigurations"/> a named sink must be known to; none configured when omitted.</param>
/// <param name="sinkChangeReplays">The <see cref="ISinkChangeReplays"/> rebuilding a read model moved to another sink; no rebuild when omitted.</param>
/// <param name="telemetry">The optional registration metrics recorder.</param>
/// <param name="logger">Optional logger for existing replay container collisions and for servers that do not answer an announcement.</param>
/// <param name="announcer">The <see cref="IReadModelAnnouncer"/> telling every server about a changed definition; only this server knows it when omitted.</param>
[StorageProvider(ProviderName = WellKnownGrainStorageProviders.ReadModelsManager)]
public partial class ReadModelsManager(
    IProjectionPipelineManager projectionPipelines,
    IStorage storage,
    IReadModelSinkProvenance provenance,
    ISinkConfigurations? sinkConfigurations = null,
    ISinkChangeReplays? sinkChangeReplays = null,
    IRegistrationTelemetry? telemetry = null,
    ILogger<ReadModelsManager>? logger = null,
    IReadModelAnnouncer? announcer = null) : Grain<ReadModelsManagerState>, IReadModelsManager
{
    readonly ILogger<ReadModelsManager> _logger = logger ?? NullLogger<ReadModelsManager>.Instance;
    readonly ISinkConfigurations _sinkConfigurations = sinkConfigurations ?? DefaultSinkConfigurations.Instance;
    readonly Dictionary<ReadModelIdentifier, ReadModelDefinition> _completed = new();
    readonly HashSet<ReadModelIdentifier> _pendingEvictions = new();
    HashSet<NamespaceState> _completedNamespaces = [];
    IEnumerable<ReadModelDefinition> _committedDefinitions = [];

    /// <inheritdoc/>
    public override Task OnActivateAsync(CancellationToken cancellationToken)
    {
        _committedDefinitions = State.ReadModels;
        if (_logger.IsEnabled(LogLevel.Warning))
        {
            ReportExisting(ReplayContainerCollisions.FindExisting(_committedDefinitions));
        }

        return base.OnActivateAsync(cancellationToken);
    }

    /// <inheritdoc/>
    public Task Ensure() => Task.CompletedTask;

    /// <inheritdoc/>
    public async Task<bool> IsUnchanged(IEnumerable<ReadModelDefinition> definitions)
    {
        ReadModelDefinition[] batch;
        try
        {
            batch = PrepareDefinitions(definitions);
        }
        catch
        {
            // Let Register report validation failures with its normal telemetry.
            return false;
        }

        if (batch.Length == 0 || _completed.Count == 0) return false;

        // A change some server has not answered yet is announced again by the next registration, so let it through.
        if (batch.Any(_ => _pendingAnnouncements.ContainsKey(_.Identifier))) return false;

        var eventStore = (EventStoreName)this.GetPrimaryKeyString();
        var (_, namespaces) = await ReadModelDefinitionProvenance.ReadNamespaceSnapshot(storage, eventStore, ServiceProvider);

        return await CheckCompletedBatch(batch, eventStore, namespaces);
    }

    /// <inheritdoc/>
    public async Task Register(IEnumerable<ReadModelDefinition> definitions)
    {
        var clientTelemetry = RegistrationRoute.For(RegistrationKind.ReadModels) == RegistrationRoute.Origin.Client ? telemetry : null;
        var failure = KernelRegistrationOutcome.Refused;
        bool changed;
        try
        {
            ReadModelDefinition[] incoming;
            using (RegistrationTelemetry.StartPhase(clientTelemetry, RegistrationKind.ReadModels, RegistrationTelemetry.PhaseName.Validating))
            {
                incoming = PrepareDefinitions(definitions);
                await EnsureExternalServiceSinks(incoming);
                ReportExisting(ReplayContainerCollisions.EnsureNoneIntroduced(incoming, State.ReadModels, allowContainerChange: false));
            }

            failure = KernelRegistrationOutcome.Failed;
            changed = await ApplyDefinitions(incoming, clientTelemetry);
        }
        catch
        {
            clientTelemetry?.Outcome(RegistrationKind.ReadModels, failure);
            throw;
        }

        clientTelemetry?.Outcome(RegistrationKind.ReadModels, changed ? KernelRegistrationOutcome.Applied : KernelRegistrationOutcome.Unchanged);
    }

    /// <inheritdoc/>
    public Task RegisterSingle(ReadModelDefinition definition) => Register([definition]);

    /// <inheritdoc/>
    public async Task UpdateDefinition(ReadModelDefinition definition)
    {
        definition.Sink.EnsureReadModelSupported();
        definition = RefinedAgainstStored(WithResolvedSink(definition));
        await EnsureExternalServiceSinks([definition]);
        EnsureSinglePublisher([definition]);
        ReportExisting(ReplayContainerCollisions.EnsureNoneIntroduced([definition], State.ReadModels, allowContainerChange: true));
        await ApplyDefinitions([definition]);
    }

    /// <inheritdoc/>
    public Task<IEnumerable<ReadModelDefinition>> GetDefinitions() => Task.FromResult(_committedDefinitions);

    /// <summary>
    /// Compares the sinks two definitions store to. A definition stored before sinks had names stores to the default sink.
    /// </summary>
    /// <param name="first">The stored <see cref="SinkDefinition"/>.</param>
    /// <param name="second">The incoming <see cref="SinkDefinition"/>.</param>
    /// <returns>True when both store to the same sink.</returns>
    static bool SameSink(SinkDefinition first, SinkDefinition second) =>
        string.Equals(first.Type.Value, second.Type.Value, StringComparison.OrdinalIgnoreCase) &&
        string.Equals(first.Name.Value.Trim(), second.Name.Value.Trim(), StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Refuses a read model whose external-service sink cannot store it, so the failure is at registration and not on the first write.
    /// </summary>
    /// <param name="definitions">The definitions being registered.</param>
    /// <returns>The task.</returns>
    /// <exception cref="ExternalServiceSinkRefused">Thrown when the external service cannot store a read model.</exception>
    async Task EnsureExternalServiceSinks(IEnumerable<ReadModelDefinition> definitions)
    {
        var external = definitions.Where(_ => _.Sink.ExternalService is not null).ToArray();
        if (external.Length == 0) return;

        var services = await storage.GetEventStore(this.GetPrimaryKeyString()).ExternalServices.GetAll();
        foreach (var definition in external)
        {
            ExternalServiceSinkValidator.EnsureDeclaration(definition);
            var name = definition.Sink.ExternalService!.Service;
            var service = services.FirstOrDefault(_ => _.Name == name)
                ?? throw new ExternalServiceSinkRefused(definition.Identifier.Value, $"there is no external service named '{name}'.");
            ExternalServiceSinkValidator.EnsureAgainst(definition, service);
        }
    }

    ReadModelDefinition[] PrepareDefinitions(IEnumerable<ReadModelDefinition> definitions)
    {
        definitions = definitions.ToArray();
        foreach (var definition in definitions)
        {
            definition.Sink.EnsureReadModelSupported();
            definition.ContainerName.EnsureValid(definition.Identifier);
        }

        // Store each definition with the sink it resolves to, so a change of that sink - the read model's own, the client's
        // default or the kernel's - is a change of the stored definition. The implicit default resolves to the definition as sent.
        definitions = definitions.Select(WithResolvedSink).Select(RefinedAgainstStored).ToArray();

        EnsureSinglePublisher(definitions);
        return definitions.ToArray();
    }

    void ReportExisting(IEnumerable<(ReadModelDefinition ReadModel, ReadModelDefinition Other, string Collection)> pairs)
    {
        var eventStore = this.GetPrimaryKeyString();
        foreach (var (readModel, other, collection) in pairs)
        {
            _logger.ReplayCollisionAlreadyRegistered(eventStore, readModel.Identifier, readModel.ContainerName, other.Identifier, other.ContainerName, collection);
        }
    }

    async Task<bool> ApplyDefinitions(IEnumerable<ReadModelDefinition> definitions, IRegistrationTelemetry? registrationTelemetry = null)
    {
        var batch = definitions.ToArray();
        if (batch.Length == 0)
        {
            return false;
        }

        using (RegistrationTelemetry.StartPhase(registrationTelemetry, RegistrationKind.ReadModels, RegistrationTelemetry.PhaseName.Detecting))
        {
            definitions = await Preflight(batch);
        }

        if (!definitions.Any())
        {
            await AnnouncePending(TimeSpan.Zero);
            return false;
        }

        using var applying = RegistrationTelemetry.StartPhase(registrationTelemetry, RegistrationKind.ReadModels, RegistrationTelemetry.PhaseName.Applying);
        var readModels = State.ReadModels.ToList();
        var modified = new List<ReadModelDefinition>();
        var changed = new List<ReadModelIdentifier>();
        var sinkChanges = new List<ReadModelIdentifier>();
        foreach (var definition in definitions)
        {
            _completed.Remove(definition.Identifier);
            var existing = readModels.Find(_ => _.Identifier == definition.Identifier);
            if (existing is not null && !SameSink(existing.Sink, definition.Sink))
            {
                sinkChanges.Add(definition.Identifier);
            }

            if (existing is not null)
            {
                // A fresh activation must also reconcile an equal persisted definition: the previous
                // activation may have persisted it and then failed before evicting the old pipelines.
                _pendingEvictions.Add(definition.Identifier);
                if (ReadModelDefinitions.AreEqual(existing, definition)) continue;
                readModels.Remove(existing);
                changed.Add(definition.Identifier);
            }

            readModels.Add(definition);
            modified.Add(definition);
        }

        // A moved read model's new sink is empty while the observers filling it are caught up. Its replays are recorded, durably,
        // before the new sink is stored: a crash before the store leaves the old sink stored, so the next registration finds the
        // change again and records the same replays once more - recording is idempotent - and a crash after it leaves them recorded.
        // The new sink is never stored without its replays. They cannot run yet: the pipelines read the sink from the read model
        // grains, which only learn the new definition below, and other servers hold pipelines for the old sink until they are told.
        var replays = new Dictionary<ReadModelIdentifier, SinkChangeReplay>();
        foreach (var identifier in sinkChanges)
        {
            if (sinkChangeReplays is not null)
            {
                replays[identifier] = await sinkChangeReplays.Request(this.GetPrimaryKeyString(), identifier);
            }
        }

        if (modified.Count > 0)
        {
            await Persist(readModels, modified);
            foreach (var identifier in changed)
            {
                NoteChange(identifier, replays.GetValueOrDefault(identifier));
            }

            WatchPendingAnnouncements();
        }

        foreach (var definition in definitions)
        {
            var readModelGrain = GrainFactory.GetReadModel(definition.Identifier, this.GetPrimaryKeyString());
            await readModelGrain.SetDefinition(definition);
        }

        foreach (var identifier in _pendingEvictions.ToArray())
        {
            await EvictProjectionsTargeting(identifier);
            _pendingEvictions.Remove(identifier);
        }

        // Now the read model grains know the new sink and this server's pipelines bound to the old one are gone. The recorded
        // replays run once every other server has dropped its own as well: a replay handled there would fill the old sink.
        await AnnounceApplied(definitions);

        foreach (var definition in definitions)
        {
            _completed[definition.Identifier] = definition;
        }

        return true;
    }

    async Task<ReadModelDefinition[]> Preflight(ReadModelDefinition[] definitions)
    {
        var eventStore = (EventStoreName)this.GetPrimaryKeyString();
        var (_, namespaces) = await ReadModelDefinitionProvenance.ReadNamespaceSnapshot(storage, eventStore, ServiceProvider);

        if (await CheckCompletedBatch(definitions, eventStore, namespaces)) return [];

        await provenance.Preserve(eventStore);

        // Preservation can overlap namespace creation. Reconsider the entire batch, not just the definitions that differed initially.
        var (store, refreshedNamespaces) = await ReadModelDefinitionProvenance.ReadNamespaceSnapshot(storage, eventStore, ServiceProvider);
        definitions = DefinitionsNeedingRegistration(definitions, refreshedNamespaces);
        await ReadModelDefinitionProvenance.EnsureDestinations(store, provenance, eventStore, definitions, refreshedNamespaces, _sinkConfigurations);
        return definitions;
    }

    ReadModelDefinition[] DefinitionsNeedingRegistration(ReadModelDefinition[] definitions, NamespaceState[] namespaces)
    {
        // The creation timestamp also invalidates completion when a namespace is recreated under the same name.
        if (!_completedNamespaces.SetEquals(namespaces))
        {
            _completed.Clear();
            _completedNamespaces = namespaces.ToHashSet();
            return definitions;
        }

        return definitions.Where(definition => !IsCompleted(definition)).ToArray();
    }

    async Task<bool> CheckCompletedBatch(ReadModelDefinition[] definitions, EventStoreName eventStore, NamespaceState[] namespaces)
    {
        // Only activation-local completion proves that SetDefinition, eviction and replays finished.
        if (!_completedNamespaces.SetEquals(namespaces) || !definitions.All(IsCompleted)) return false;

        // Retained and submitted routes are identical, so one check per destination covers both without inventorying storage.
        await ReadModelDefinitionProvenance.EnsureDestinations(null, provenance, eventStore, definitions, namespaces, _sinkConfigurations);
        return true;
    }

    ReadModelDefinition RefinedAgainstStored(ReadModelDefinition definition) =>
        ReadModelDefinitions.RefinedAgainst(State.ReadModels.FirstOrDefault(_ => _.Identifier == definition.Identifier), definition);

    bool IsCompleted(ReadModelDefinition definition) =>
        _completed.TryGetValue(definition.Identifier, out var completed) && ReadModelDefinitions.AreEqual(completed, definition);

    async Task Persist(List<ReadModelDefinition> readModels, IEnumerable<ReadModelDefinition> modified)
    {
        // A failed write must not leave the in-memory state ahead of storage: the definition would then compare as
        // unchanged on the client's retry and never be persisted.
        var previous = State.ReadModels;
        State.ReadModels = readModels;
        State.Modified = modified.ToArray();
        try
        {
            await WriteStateAsync();
        }
        catch
        {
            State.ReadModels = previous;
            State.Modified = [];
            throw;
        }

        _committedDefinitions = readModels;
    }

    /// <summary>
    /// Gives a definition the sink it resolves to, refusing one naming a sink the kernel has no configuration for, or one that cannot
    /// store its kind of read model.
    /// </summary>
    /// <param name="definition">The <see cref="ReadModelDefinition"/> about to be stored.</param>
    /// <returns>The definition with its resolved sink.</returns>
    /// <exception cref="UnknownSinkName">Thrown when the named sink is not configured.</exception>
    /// <exception cref="SinkConfigurationIsForAnotherKindOfReadModel">Thrown when the named sink cannot store the read model.</exception>
    ReadModelDefinition WithResolvedSink(ReadModelDefinition definition)
    {
        var resolved = _sinkConfigurations.ResolveFor(definition, SinkConfigurationRules.IsGraph(definition.Sink.Type));
        return resolved.IsImplicitDefault
            ? definition
            : definition with { Sink = definition.Sink with { Type = resolved.Type, Name = resolved.Name } };
    }

    /// <summary>
    /// Refuses definitions that would make two targets publish the same event type to the same event sequence.
    /// </summary>
    /// <param name="incoming">The <see cref="ReadModelDefinition">definitions</see> about to be stored.</param>
    /// <exception cref="EventPublisherConflict">Thrown when a destination and event type would have two publishers.</exception>
    void EnsureSinglePublisher(IEnumerable<ReadModelDefinition> incoming)
    {
        var incomingList = incoming.ToArray();
        var incomingIds = incomingList.Select(_ => _.Identifier).ToHashSet();
        var publishers = State.ReadModels.Where(_ => !incomingIds.Contains(_.Identifier)).Concat(incomingList)
            .Where(_ => _.Sink.EventSequence is not null)
            .ToArray();
        var seen = new Dictionary<(EventSequenceId Destination, EventTypeId EventType), ReadModelIdentifier>();
        foreach (var publisher in publishers)
        {
            var configuration = publisher.Sink.EventSequence!;
            var key = (configuration.Destination, EventType: configuration.EventType.Id);
            if (seen.TryGetValue(key, out var first) && first != publisher.Identifier)
            {
                throw new EventPublisherConflict(key.Destination, key.EventType, first, publisher.Identifier);
            }

            seen[key] = publisher.Identifier;
        }
    }

    /// <summary>
    /// Evicts the cached pipeline of every projection that targets a read model whose definition just
    /// changed, so the next event delivered to it rebuilds its pipeline - and the sink bound to it -
    /// from the definition just written, rather than the one in effect when the pipeline was first built.
    /// </summary>
    /// <remarks>
    /// A projection's own re-registration is a no-op whenever its field mappings are unchanged, even
    /// when the read model it targets changed underneath it - re-registering a client's unchanged
    /// projection logic every reconnect is the common case this exists to keep free, and the projection
    /// definition carries no copy of the read model's own definition to compare against. Nothing else
    /// in that path learns that this read model's definition changed, so without this call a pipeline
    /// built against a superseded container name (or any other change in the read model's definition,
    /// such as a different naming policy) keeps writing to it until the silo restarts.
    /// </remarks>
    /// <param name="readModel">The <see cref="ReadModelIdentifier"/> whose definition changed.</param>
    async Task EvictProjectionsTargeting(ReadModelIdentifier readModel)
    {
        var eventStore = (EventStoreName)this.GetPrimaryKeyString();
        var projectionsManager = GrainFactory.GetGrain<IProjectionsManager>(eventStore);
        var projectionDefinitions = await projectionsManager.GetProjectionDefinitions();
        var targeting = projectionDefinitions.Where(_ => _.ReadModel == readModel).Select(_ => _.Identifier).ToArray();
        if (targeting.Length == 0)
        {
            return;
        }

        var namespaces = GrainFactory.GetGrain<INamespaces>(eventStore);
        var allNamespaces = await namespaces.GetAll();
        foreach (var @namespace in allNamespaces)
        {
            foreach (var projectionId in targeting)
            {
                projectionPipelines.EvictFor(eventStore, @namespace, projectionId);
            }
        }
    }
}
