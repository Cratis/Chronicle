// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Contracts.Events;
using Cratis.Chronicle.Events.EventSequences.Migrations;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Patterns;
using Cratis.Chronicle.Registrations;
using Cratis.Chronicle.Registrations.Telemetry;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.EventTypes;

/// <summary>
/// Validates and shapes event type registrations on their way into storage.
/// </summary>
/// <param name="grainFactory"><see cref="IGrainFactory"/> for appending the system events new generations produce.</param>
/// <remarks>
/// This is where registration's rules live - the migration chain has to be unbroken, a schema may not change
/// under a generation that already exists, and a new generation is a fact the system event log records. The
/// artifacts state what is being asked for; this decides whether it is allowed and what it means.
/// </remarks>
public sealed partial class EventTypeRegistrar(IGrainFactory grainFactory)
{
    readonly ILogger<EventTypeRegistrar> _logger = NullLogger<EventTypeRegistrar>.Instance;
    readonly HashSet<string> _strictEventStores = new(StringComparer.Ordinal);

    /// <summary>
    /// Initializes a registrar with structured warnings for protection changes.
    /// </summary>
    /// <param name="grainFactory">The grain factory.</param>
    /// <param name="logger">The logger.</param>
    /// <param name="options">The server-side schema evolution policy.</param>
    public EventTypeRegistrar(IGrainFactory grainFactory, ILogger<EventTypeRegistrar> logger, IOptions<ChronicleOptions>? options = null) : this(grainFactory)
    {
        _logger = logger;
        _strictEventStores = new(options?.Value.StrictEventTypeSchemaEventStores ?? [], StringComparer.Ordinal);
    }

    /// <summary>
    /// Registers event types into an event store, validating them and recording what changed.
    /// </summary>
    /// <param name="eventStore">The event store to register into.</param>
    /// <param name="types">The registrations to write.</param>
    /// <param name="skipValidation">Whether to skip the migration and schema checks.</param>
    /// <param name="storage">The <see cref="IStorage"/> holding the event types.</param>
    /// <param name="eventTypesCacheClient">Client for evicting the event type cache on every silo.</param>
    /// <param name="patternCapture">The <see cref="IPatternCapture"/> to keep observing every registered event type.</param>
    /// <param name="telemetry">The optional registration metrics recorder.</param>
    /// <returns>Whether the registration changed stored event types.</returns>
    /// <exception cref="MissingEventTypeMigrators">Thrown when a migrated event type declares no migrators.</exception>
    /// <exception cref="MissingFirstGenerationForEventType">Thrown when the migration chain has no first generation.</exception>
    /// <exception cref="MissingMigrationForEventTypeGeneration">Thrown when a generation in the chain has no migration.</exception>
    /// <exception cref="EventTypeSchemaChanged">Thrown when a stored generation's schema changed under it.</exception>
    /// <exception cref="AggregateException">Thrown after finalization when multiple conditional registrations conflict.</exception>
    public async Task<bool> Register(
        EventStoreName eventStore,
        IEnumerable<EventTypeRegistration> types,
        bool skipValidation,
        IStorage storage,
        IEventTypesCacheClient eventTypesCacheClient,
        IPatternCapture patternCapture,
        IRegistrationTelemetry? telemetry = null)
    {
        var eventTypesStorage = storage.GetEventStore(eventStore).EventTypes;
        var allowEvolution = !skipValidation && !_strictEventStores.Contains(eventStore.Value);

        // The gRPC-deserialized sequence backing a repeated field is not guaranteed to support more than
        // one enumeration - and this method enumerates it twice, once to validate and once to build what
        // gets stored. Materializing it once up front is what makes the second pass see anything at all;
        // without this, a client's registration silently persisted nothing while still reporting success (#86).
        var typesList = types.ToList();

        Dictionary<EventTypeId, EventTypeDefinition> stored;
        List<EventTypeToRegister> eventTypesToRegister;
        List<NewGenerations> newGenerationsPerEventType;
        using (RegistrationTelemetry.StartPhase(telemetry, RegistrationKind.EventTypes, RegistrationTelemetry.PhaseName.Validating))
        {
            // A client registers every event type it knows about in one call, and every check below - does the event
            // type exist, does this generation exist, has its schema changed - is answered by what is already stored.
            // Reading all of it once keeps registration at a couple of round trips instead of a handful per event type.
            stored = (await eventTypesStorage.GetAllDefinitions()).ToDictionary(_ => _.Id);

            if (!skipValidation)
            {
                await ValidateAll(typesList, stored, allowEvolution);
            }

            (eventTypesToRegister, newGenerationsPerEventType) = await BuildRegistrations(typesList, stored, skipValidation, allowEvolution);
        }

        using var applying = RegistrationTelemetry.StartPhase(telemetry, RegistrationKind.EventTypes, RegistrationTelemetry.PhaseName.Applying);
        var evolved = false;
        var registrationsWithSchemas = eventTypesToRegister;
        if (allowEvolution)
        {
            eventTypesToRegister = await EvolveExistingSchemas(eventTypesToRegister, stored, eventTypesStorage, async evolution =>
            {
                evolved = true;
                await eventTypesCacheClient.Invalidate(eventStore, evolution.EventTypeId);
                if (evolution.Classification == nameof(SchemaEvolutionKind.Additive))
                {
                    var sequence = grainFactory.GetSystemEventSequence(eventStore);
                    await sequence.Append(evolution.EventTypeId.Value, evolution);
                    _logger.EventTypeSchemaEvolved(evolution.EventTypeId.Value, evolution.Generation.Value, evolution.Classification);
                }
            });
        }

        foreach (var generation in eventTypesToRegister.SelectMany(registration => registration.Definition.Generations))
        {
            JsonSchemaAnnotations.RemoveJsonRequiredComments(generation.Schema);
        }

        // Evict the event type cache on every silo whenever a registration actually changed the stored
        // representation - a new generation, or a different owner, source, or tombstone. Idempotent
        // re-registrations report no change, so client reconnects do not trigger cluster-wide eviction.
        var conditional = await RegisterNewGenerations(eventTypesStorage, eventTypesToRegister, newGenerationsPerEventType);
        var mutated = (await eventTypesStorage.Register(conditional.Remaining)).Concat(conditional.Mutated).Distinct().ToArray();
        LogAddedProtectionMetadata(registrationsWithSchemas, stored);

        // Read the registered definitions once. Each invalidation below makes the next registry read reload every event
        // type, so reading them one at a time reloaded the whole registry once per changed type.
        var registered = mutated.Length == 0
            ? new Dictionary<EventTypeId, EventTypeDefinition>()
            : (await eventTypesStorage.GetAllDefinitions()).ToDictionary(_ => _.Id);
        foreach (var eventTypeId in mutated)
        {
            var definition = registered.TryGetValue(eventTypeId, out var known) ? known : await eventTypesStorage.GetDefinition(eventTypeId);
            await eventTypesStorage.RecordMigrationsVersion(eventTypeId, EventTypeMigrationsVersion.For(definition.Migrations), definition.Migrations);
            await eventTypesCacheClient.Invalidate(eventStore, eventTypeId);
        }

        await AppendSystemEventsForNewGenerations(eventStore, conditional.Added);
        await CapturePatternsForNewEventTypes(patternCapture, eventStore, mutated);
        ThrowConflicts(conditional.Conflicts);
        return evolved || mutated.Length > 0 || conditional.Added.Count > 0;
    }

    /// <summary>
    /// Checks whether registrations would be accepted by <see cref="Register"/>, without writing anything.
    /// </summary>
    /// <param name="eventStore">The event store to check against.</param>
    /// <param name="types">The registrations to check.</param>
    /// <param name="storage">The <see cref="IStorage"/> holding the event types.</param>
    /// <returns>One result per registration, in the order given.</returns>
    /// <remarks>
    /// Applies exactly the checks <see cref="Register"/> applies with validation on, against what is stored, and only reads:
    /// no event type is written, no system event is appended and no cache is evicted.
    /// </remarks>
    public async Task<IReadOnlyList<EventTypeCheckResult>> Check(
        EventStoreName eventStore,
        IEnumerable<EventTypeRegistration> types,
        IStorage storage)
    {
        var typesList = types.ToList();
        var stored = (await storage.GetEventStore(eventStore).EventTypes.GetAllDefinitions()).ToDictionary(_ => _.Id);
        var results = new List<EventTypeCheckResult>();

        foreach (var eventType in typesList)
        {
            results.Add(await CheckRegistration(eventType, StoredFor(stored, eventType), !_strictEventStores.Contains(eventStore.Value)));
        }

        return results;
    }

    static async Task<EventTypeCheckResult> CheckRegistration(EventTypeRegistration eventType, EventTypeDefinition? storedDefinition, bool allowEvolution)
    {
        try
        {
            return await CheckReadableRegistration(eventType, storedDefinition, allowEvolution);
        }
        catch (EventTypePropertyEvolutionRejected ex)
        {
            return EventTypeCheckResult.Reject(eventType.Type.Id, eventType.Type.Generation, ex.Message, "default", ex.Path);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // A schema or migration that cannot even be read must not abort the check for the other registrations.
            return EventTypeCheckResult.Reject(eventType.Type.Id, eventType.Type.Generation, $"The event type could not be processed: {ex.Message}");
        }
    }

    static async Task<EventTypeCheckResult> CheckReadableRegistration(EventTypeRegistration eventType, EventTypeDefinition? storedDefinition, bool allowEvolution)
    {
        var id = eventType.Type.Id;
        var generation = eventType.Type.Generation;

        if (EventTypeMigrationValidation.FindChainProblem(id, generation, eventType.Migrations) is { } chainProblem)
        {
            return EventTypeCheckResult.Reject(id, generation, chainProblem.Message);
        }

        var canEvolve = CanEvolve(eventType, storedDefinition, allowEvolution);
        var classification = await ClassifyRegistration(eventType, storedDefinition, canEvolve);
        if (await EventTypeSchemaComparison.FindProblem(eventType, storedDefinition, canEvolve) is { } schemaProblem)
        {
            return EventTypeCheckResult.Reject(
                id,
                schemaProblem.Generation,
                new EventTypeSchemaChanged(id, schemaProblem.Generation).Message,
                schemaProblem.Difference.Keyword,
                schemaProblem.Difference.Path) with
            {
                Classification = classification
            };
        }

        try
        {
            await CreateEventTypeToRegister(eventType, false, storedDefinition, allowEvolution);
        }
        catch (EventTypeSchemaChanged ex)
        {
            return EventTypeCheckResult.Reject(id, generation, ex.Message, "protection", "$");
        }
        catch (InvalidMigrationPropertyForEventType ex)
        {
            return EventTypeCheckResult.Reject(id, generation, ex.Message);
        }

        return await FlagAddedProtection(EventTypeCheckResult.Accept(id, generation) with { Classification = classification }, eventType, storedDefinition, canEvolve);
    }

    /// <summary>
    /// Re-subscribes pattern capture when a registration actually introduced something new.
    /// </summary>
    /// <param name="patternCapture">The <see cref="IPatternCapture"/> to subscribe with.</param>
    /// <param name="eventStore">The <see cref="EventStoreName"/> that was registered against.</param>
    /// <param name="mutated">The event types the registration changed.</param>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// Pattern capture subscribes to the event types that exist at the time it subscribes, and a server starting
    /// against a store no client has connected to yet has none - so without this, a first run captures nothing at
    /// all until the next restart. Gated on the registration having changed something, so a client reconnecting and
    /// re-registering the same types does not re-subscribe on every connect.
    /// </remarks>
    static async Task CapturePatternsForNewEventTypes(IPatternCapture patternCapture, EventStoreName eventStore, IEnumerable<EventTypeId> mutated)
    {
        if (!mutated.Any())
        {
            return;
        }

        await patternCapture.SubscribeAcrossNamespaces(eventStore);
    }

    static async Task ValidateAll(List<EventTypeRegistration> types, Dictionary<EventTypeId, EventTypeDefinition> stored, bool allowEvolution)
    {
        foreach (var eventType in types)
        {
            EventTypeMigrationValidation.ValidateChain(eventType.Type.Id, eventType.Type.Generation, eventType.Migrations);
            await ValidateSchemaNotChanged(eventType, StoredFor(stored, eventType), allowEvolution);
        }
    }

    static async Task<(List<EventTypeToRegister> ToRegister, List<NewGenerations> NewGenerations)> BuildRegistrations(
        List<EventTypeRegistration> types,
        Dictionary<EventTypeId, EventTypeDefinition> stored,
        bool skipValidation,
        bool allowEvolution)
    {
        var eventTypesToRegister = new List<EventTypeToRegister>();
        var newGenerationsPerEventType = new List<NewGenerations>();

        foreach (var eventType in types)
        {
            newGenerationsPerEventType.Add(GetNewGenerations(eventType, StoredFor(stored, eventType)));
            eventTypesToRegister.Add(await CreateEventTypeToRegister(eventType, skipValidation, StoredFor(stored, eventType), allowEvolution));
        }

        return (eventTypesToRegister, newGenerationsPerEventType);
    }

    static EventTypeDefinition? StoredFor(Dictionary<EventTypeId, EventTypeDefinition> stored, EventTypeRegistration eventType) =>
        stored.GetValueOrDefault(new EventTypeId(eventType.Type.Id));

    static NewGenerations GetNewGenerations(EventTypeRegistration eventType, EventTypeDefinition? storedDefinition)
    {
        var eventTypeId = new EventTypeId(eventType.Type.Id);
        var storedGenerations = storedDefinition?.Generations.Select(_ => _.Generation).ToHashSet() ?? [];

        var generations = eventType.Generations
            .Select(_ => (Generation: new EventTypeGeneration(_.Generation), _.Schema))
            .Where(_ => !storedGenerations.Contains(_.Generation))
            .ToList();

        if (eventType.Generations.Count == 0 && !storedGenerations.Contains(new EventTypeGeneration(eventType.Type.Generation)))
        {
            generations.Add((new EventTypeGeneration(eventType.Type.Generation), eventType.Schema));
        }

        return new(eventTypeId, storedDefinition is not null, generations);
    }

    static async Task<EventTypeToRegister> CreateEventTypeToRegister(EventTypeRegistration eventType, bool skipValidation, EventTypeDefinition? storedDefinition, bool allowEvolution)
    {
        var canEvolve = CanEvolve(eventType, storedDefinition, allowEvolution);
        var generations = await ParseGenerations(eventType, skipValidation ? null : storedDefinition, canEvolve);
        RefineAgainstStored(generations, storedDefinition, eventType.Type.Id, canEvolve);

        var migrations = eventType.Migrations
            .Where(m => m.FromGeneration != m.ToGeneration)
            .Select(m => CreateMigration(eventType.Type.Id, m, generations, skipValidation))
            .ToList();

        var definition = new EventTypeDefinition(
            eventType.Type.ToChronicle().Id,
            (Concepts.Events.EventTypeOwner)(int)eventType.Owner,
            eventType.Type.Tombstone,
            generations,
            migrations);

        return new(
            definition,
            (Concepts.Events.EventTypeSource)(int)eventType.Source,
            (Concepts.Events.EventTypeVisibility)(int)eventType.Visibility,
            eventType.EventStore ?? string.Empty);
    }

    static async Task<List<Concepts.Events.EventTypeGenerationDefinition>> ParseGenerations(
        EventTypeRegistration eventType,
        EventTypeDefinition? stored,
        bool allowEvolution)
    {
        var definitions = eventType.Generations.Count > 0
            ? eventType.Generations
            : [new Contracts.Events.EventTypeGenerationDefinition { Generation = eventType.Type.Generation, Schema = eventType.Schema }];
        var generations = new List<Concepts.Events.EventTypeGenerationDefinition>();
        foreach (var definition in definitions)
        {
            var previous = stored?.Generations.FirstOrDefault(_ => _.Generation.Value == definition.Generation);
            var schema = await EventTypeRegistrationSchema.Read(eventType.Type.Id, definition, previous?.Schema, allowEvolution);
            generations.Add(new Concepts.Events.EventTypeGenerationDefinition(definition.Generation, schema));
        }
        return generations;
    }

    static void RefineAgainstStored(List<Concepts.Events.EventTypeGenerationDefinition> generations, EventTypeDefinition? storedDefinition, string eventTypeId, bool allowEvolution)
    {
        for (var index = 0; index < generations.Count; index++)
        {
            var incoming = generations[index];
            var stored = storedDefinition?.Generations.FirstOrDefault(_ => _.Generation == incoming.Generation);
            if (stored is null)
            {
                continue;
            }

            var subset = allowEvolution && SchemaEvolution.Classify(stored.Schema, incoming.Schema) == SchemaEvolutionKind.Subset;
            var refined = subset ? stored.Schema : stored.Schema.MorePrecise(incoming.Schema);
            if (!stored.Schema.HasCompatibleProtectionMetadata(refined))
            {
                throw new EventTypeSchemaChanged(eventTypeId, incoming.Generation.Value);
            }

            generations[index] = incoming with { Schema = refined };
        }
    }

    static JsonObject ParseJmesPath(string? jmesPath) =>
        string.IsNullOrEmpty(jmesPath)
            ? new JsonObject()
            : JsonNode.Parse(jmesPath)?.AsObject() ?? new JsonObject();

    static Concepts.Events.EventTypeMigrationDefinition CreateMigration(
        string eventTypeId,
        Contracts.Events.EventTypeMigrationDefinition migration,
        List<Concepts.Events.EventTypeGenerationDefinition> generations,
        bool skipValidation)
    {
        var definition = new Concepts.Events.EventTypeMigrationDefinition(
            migration.FromGeneration,
            migration.ToGeneration,
            [],
            ParseJmesPath(migration.UpcastJmesPath),
            ParseJmesPath(migration.DowncastJmesPath));

        if (!skipValidation)
        {
            EventTypeMigrationValidation.ValidateProperties(eventTypeId, definition, generations);
        }

        return definition;
    }

    static async Task ValidateSchemaNotChanged(EventTypeRegistration eventType, EventTypeDefinition? storedDefinition, bool allowEvolution)
    {
        if (await EventTypeSchemaComparison.FindProblem(eventType, storedDefinition, CanEvolve(eventType, storedDefinition, allowEvolution)) is { } problem)
        {
            throw new EventTypeSchemaChanged(eventType.Type.Id, problem.Generation);
        }
    }

    static IEnumerable<(Concepts.Events.EventTypeGenerationDefinition Generation, string Path)> AddedProtectionPaths(
        EventTypeToRegister registration,
        Dictionary<EventTypeId, EventTypeDefinition> stored)
    {
        var previous = stored.GetValueOrDefault(registration.Definition.Id);
        foreach (var generation in registration.Definition.Generations)
        {
            var existing = previous?.Generations.FirstOrDefault(item => item.Generation == generation.Generation);
            if (existing is null)
            {
                continue;
            }

            foreach (var path in existing.Schema.AddedProtectionMetadataPaths(generation.Schema))
            {
                yield return (generation, path);
            }
        }
    }

    static async Task AppendFor(IEventSequence systemEventSequence, NewGenerations newGenerations)
    {
        var eventSourceId = (EventSourceId)newGenerations.EventTypeId.Value;

        if (!newGenerations.EventTypeAlreadyStored)
        {
            var firstGeneration = newGenerations.Generations.OrderBy(_ => _.Generation.Value).First();
            await systemEventSequence.Append(
                eventSourceId,
                new EventTypeAdded(newGenerations.EventTypeId, firstGeneration.Generation, firstGeneration.Schema));
            return;
        }

        foreach (var (generation, schema) in newGenerations.Generations)
        {
            await systemEventSequence.Append(
                eventSourceId,
                new EventTypeGenerationAdded(newGenerations.EventTypeId, generation, schema));
        }
    }

    void LogAddedProtectionMetadata(IEnumerable<EventTypeToRegister> registrations, Dictionary<EventTypeId, EventTypeDefinition> stored)
    {
        foreach (var registration in registrations)
        {
            foreach (var (generation, path) in AddedProtectionPaths(registration, stored))
            {
                _logger.ComplianceMetadataAddedToExistingGeneration(registration.Definition.Id.Value, generation.Generation.Value, path);
            }
        }
    }

    async Task AppendSystemEventsForNewGenerations(EventStoreName eventStore, IEnumerable<NewGenerations> newGenerationsPerEventType)
    {
        var withNewGenerations = newGenerationsPerEventType.Where(_ => _.Generations.Count > 0).ToList();

        if (withNewGenerations.Count == 0)
        {
            return;
        }

        var systemEventSequence = grainFactory.GetSystemEventSequence(eventStore);

        foreach (var newGenerations in withNewGenerations)
        {
            await AppendFor(systemEventSequence, newGenerations);
        }
    }
}
