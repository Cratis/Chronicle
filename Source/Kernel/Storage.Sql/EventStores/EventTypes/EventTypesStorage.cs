// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data;
using System.Reactive.Subjects;
using System.Text.Json;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.EventTypes;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Storage.Sql.EventStores.EventTypes;

/// <summary>
/// Represents an implementation of <see cref="IEventTypesStorage"/> for SQL.
/// </summary>
/// <param name="eventStore">The name of the event store.</param>
/// <param name="database">The <see cref="IDatabase"/> to use for storage operations.</param>
/// <param name="logger">Optional <see cref="ILogger{EventTypesStorage}"/> for logging.</param>
public partial class EventTypesStorage(EventStoreName eventStore, IDatabase database, ILogger<EventTypesStorage>? logger = null) : IEventTypesStorage
{
    const int MaxMigrationVersionAttempts = 5;
    static readonly JsonSerializerOptions _migrationJsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
    readonly ILogger<EventTypesStorage> _logger = logger ?? NullLogger<EventTypesStorage>.Instance;

    /// <inheritdoc/>
    public async Task<bool> Register(Concepts.Events.EventType type, JsonSchema schema, EventTypeOwner owner = EventTypeOwner.Client, EventTypeSource source = EventTypeSource.Code, EventTypeVisibility visibility = EventTypeVisibility.Unspecified, string origin = "")
    {
        await using var scope = await database.EventStore(eventStore);

        var existing = await scope.DbContext.EventTypes.AsNoTracking().WhereExact(scope.DbContext, _ => _.Id, type.Id).FirstOrDefaultAsync();
        var eventType = PrepareSingle(existing, new(type, owner, source, schema, visibility, origin));
        if (eventType is null)
        {
            return false;
        }

        await SaveRegistration(scope.DbContext, existing, eventType);
        return true;
    }

    /// <inheritdoc/>
    public async Task<bool> Register(EventTypeDefinition definition)
    {
        await using var scope = await database.EventStore(eventStore);
        return await RegisterDefinition(scope.DbContext, new(definition, EventTypeSource.Code));
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<EventTypeId>> Register(IEnumerable<EventTypeToRegister> eventTypes)
    {
        var registrations = eventTypes.ToList();
        if (registrations.Count == 0)
        {
            return [];
        }

        var ids = registrations.Select(_ => _.Definition.Id).Distinct().ToList();
        await using var scope = await database.EventStore(eventStore);
        var context = scope.DbContext;
        return await context.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            context.ChangeTracker.Clear();

            // Guard the read/merge/write as a unit so a concurrent registration cannot lose a generation.
            await using var transaction = await context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            var stored = await ReadBatch(context, ids);
            var changed = ApplyBatch(context, registrations, stored);
            if (changed.Count > 0)
            {
                await context.SaveChangesAsync();
            }

            await transaction.CommitAsync();
            return changed;
        });
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<EventTypeDefinition>> GetAllDefinitions()
    {
        await using var scope = await database.EventStore(eventStore);
        var eventTypes = await scope.DbContext.EventTypes.ToListAsync();
        return eventTypes.ConvertAll(static eventType => eventType.ToDefinition());
    }

    /// <inheritdoc/>
    public async Task<EventTypeDefinition> GetDefinition(EventTypeId eventTypeId)
    {
        var eventType = await GetSpecificEventType(eventTypeId);
        if (eventType is null)
        {
            var schema = await GetFor(eventTypeId);
            return new EventTypeDefinition(
                eventTypeId,
                EventTypeOwner.None,
                false,
                [new EventTypeGenerationDefinition(schema.Type.Generation, schema.Schema)],
                []);
        }

        return eventType.ToDefinition();
    }

    /// <inheritdoc/>
    public async Task<bool> ReplaceSchema(EventTypeId eventTypeId, EventTypeGeneration generation, JsonSchema schema)
    {
        await using var scope = await database.EventStore(eventStore);
        var rows = scope.DbContext.EventTypes.WhereExact(scope.DbContext, item => item.Id, eventTypeId);
        var stored = await rows.AsNoTracking().FirstOrDefaultAsync();
        if (stored is null || !stored.Schemas.TryGetValue(generation.Value, out var previous))
        {
            return false;
        }
        if (JsonNode.DeepEquals(JsonNode.Parse(previous), schema.Node))
        {
            return false;
        }

        var schemas = new Dictionary<uint, string>(stored.Schemas) { [generation.Value] = schema.ToJson() };
        return await rows.ExecuteUpdateAsync(setters => setters.SetProperty(item => item.Schemas, schemas)) > 0;
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<EventTypeSchema>> GetLatestForAllEventTypes()
    {
        await using var scope = await database.EventStore(eventStore);
        var eventTypes = await scope.DbContext.EventTypes.ToListAsync();
        return eventTypes.ConvertAll(LatestFor);
    }

    /// <inheritdoc/>
    public ISubject<IEnumerable<EventTypeSchema>> ObserveLatestForAllEventTypes() => LiveQuery.Observe(GetLatestForAllEventTypes, database, "event-types", watch: WatchedTables.Of(() => database.EventStore(eventStore), context => context.EventTypes));

    /// <inheritdoc/>
    public async Task<IEnumerable<EventTypeSchema>> GetFor(IEnumerable<EventTypeId> eventTypeIds)
    {
        var ids = eventTypeIds.ToList();
        await using var scope = await database.EventStore(eventStore);
        var eventTypes = await scope.DbContext.EventTypes.WhereExactEventTypes(scope.DbContext, e => e.Id, ids).ToListAsync();
        return eventTypes.Select(_ => _.ToKernel());
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<EventTypeSchema>> GetFor(IEnumerable<Concepts.Events.EventType> eventTypes)
    {
        var eventTypesList = eventTypes.ToList();
        var ids = eventTypesList.ConvertAll(et => et.Id);
        await using var scope = await database.EventStore(eventStore);
        var storedTypes = await scope.DbContext.EventTypes.WhereExactEventTypes(scope.DbContext, e => e.Id, ids).ToListAsync();
        var storedTypeMap = storedTypes.ToDictionary(s => s.Id);
        return eventTypesList
            .Where(et => storedTypeMap.TryGetValue(et.Id, out var storedType) && storedType.Schemas.ContainsKey(et.Generation))
            .Select(et => storedTypeMap[et.Id].ToKernel(et.Generation));
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<EventTypeSchema>> GetAllGenerationsForEventType(Concepts.Events.EventType eventType)
    {
        var storedEventType = await GetSpecificEventType(eventType.Id);
        if (storedEventType is null)
        {
            return [];
        }

        return storedEventType.Schemas.Select(kvp => storedEventType.ToKernel(new EventTypeGeneration(kvp.Key)));
    }

    /// <inheritdoc/>
    public async Task<EventTypeSchema> GetFor(EventTypeId type, EventTypeGeneration? generation = null)
    {
        generation ??= EventTypeGeneration.First;
        var eventType = await GetSpecificEventType(type) ?? throw new UnknownEventType(eventStore, type);
        if (!eventType.Schemas.ContainsKey(generation))
        {
            throw new MissingEventSchemaForEventType(
                eventStore,
                type,
                generation);
        }

        return eventType.ToKernel(generation);
    }

    /// <inheritdoc/>
    public async Task<bool> HasFor(EventTypeId type, EventTypeGeneration? generation = null)
    {
        generation ??= EventTypeGeneration.First;
        var eventType = await GetSpecificEventType(type);
        return eventType?.Schemas.ContainsKey(generation) ?? false;
    }

    static Task<Dictionary<EventTypeId, EventType>> ReadBatch(EventStoreDbContext context, List<EventTypeId> ids) =>
        context.EventTypes.WhereExactEventTypes(context, _ => _.Id, ids).ToDictionaryAsync(_ => _.Id);

    static HashSet<EventTypeId> ApplyBatch(EventStoreDbContext context, List<EventTypeToRegister> registrations, Dictionary<EventTypeId, EventType> stored)
    {
        var changed = new HashSet<EventTypeId>();
        foreach (var registration in registrations)
        {
            var definition = registration.Definition;
            var id = definition.Id;
            var existing = stored.GetValueOrDefault(id);
            var candidate = PrepareRegistration(existing, registration);
            if (candidate is null)
            {
                continue;
            }

            if (existing is null)
            {
                stored[id] = candidate;
                context.EventTypes.Add(candidate);
            }
            else
            {
                context.Entry(existing).CurrentValues.SetValues(candidate);
            }

            changed.Add(id);
        }

        return changed;
    }

    static EventType? PrepareRegistration(EventType? existing, EventTypeToRegister registration)
    {
        var definition = registration.Definition;
        var generations = definition.Generations.ToList();
        if (generations.Count != 1 || definition.Migrations.Any())
        {
            return PrepareDefinition(existing, registration, generations);
        }

        var generation = generations[0];
        return PrepareSingle(existing, new(
            new(definition.Id, generation.Generation, definition.Tombstone),
            definition.Owner,
            registration.Source,
            generation.Schema,
            registration.Visibility,
            registration.Origin));
    }

    static EventType? PrepareSingle(EventType? existing, EventTypeSchema schema)
    {
        var candidate = schema.ToSql();
        if (existing is null)
        {
            return candidate;
        }

        candidate.Visibility = ResolveVisibility(existing, candidate.Visibility);
        if (HasSameMetadata(existing, candidate) && HasSameSchema(existing, candidate, schema.Type.Generation))
        {
            return null;
        }

        candidate.MigrationVersionsJson = existing.MigrationVersionsJson;
        return PreserveStoredContent(existing, candidate);
    }

    static EventType PreserveStoredContent(EventType existing, EventType incoming)
    {
        // A simple registration carries one schema and no migration knowledge.
        incoming.Schemas = MergeSchemas(existing.Schemas, incoming.Schemas);
        incoming.MigrationsJson = existing.MigrationsJson;
        return incoming;
    }

    static EventType? PrepareDefinition(EventType? existing, EventTypeToRegister registration, List<EventTypeGenerationDefinition> generations)
    {
        var definition = registration.Definition;

        // Serialize the effective chain before ToSql's legacy fallback can turn a failed write into an empty list.
        var migrationsJson = PrepareMigrations(existing, definition.Migrations);
        var candidate = (definition with { Generations = generations, Migrations = [] }).ToSql();
        candidate.MigrationsJson = migrationsJson;
        candidate.Source = registration.Source;
        candidate.Visibility = ResolveVisibility(existing, registration.Visibility);
        candidate.Origin = registration.Origin ?? string.Empty;
        if (existing is null)
        {
            return candidate;
        }

        candidate.MigrationVersionsJson = existing.MigrationVersionsJson;
        candidate.Schemas = MergeSchemas(existing.Schemas, candidate.Schemas);

        var unchanged = HasSameMetadata(existing, candidate) && existing.MigrationsJson == candidate.MigrationsJson &&
            existing.Schemas.Count == candidate.Schemas.Count &&
            candidate.Schemas.All(_ => existing.Schemas.TryGetValue(_.Key, out var storedSchema) && storedSchema == _.Value);
        return unchanged ? null : candidate;
    }

    static EventTypeVisibility ResolveVisibility(EventType? existing, EventTypeVisibility requested) =>
        requested == EventTypeVisibility.Unspecified && existing is not null ? existing.Visibility : requested;

    static bool HasSameSchema(EventType existing, EventType candidate, EventTypeGeneration generation) =>
        existing.Schemas.TryGetValue(generation, out var storedSchema) &&
        JsonSchemaCompatibilityExtensions.EqualsIgnoringAnnotations(storedSchema, candidate.Schemas[generation]);

    static bool HasSameMetadata(EventType left, EventType right) =>
        (left.Owner, left.Source, left.Tombstone, left.Visibility, left.Origin) ==
        (right.Owner, right.Source, right.Tombstone, right.Visibility, right.Origin);

    static Dictionary<uint, string> MergeSchemas(IDictionary<uint, string> stored, IDictionary<uint, string> incoming)
    {
        var schemas = new Dictionary<uint, string>(stored);

        // Omitted schemas and stored annotations survive when the structural schema is unchanged.
        foreach (var (generation, schema) in incoming.Where(_ => !stored.TryGetValue(_.Key, out var previous) ||
            !JsonSchemaCompatibilityExtensions.EqualsIgnoringAnnotations(previous, _.Value)))
        {
            schemas[generation] = schema;
        }
        return schemas;
    }

    static string PrepareMigrations(EventType? existing, IEnumerable<EventTypeMigrationDefinition> incoming)
    {
        var stored = existing?.ToDefinition().Migrations.ToList() ?? [];
        var migrations = MergeMigrations(stored, incoming);
        return existing is not null && MigrationsEqual(stored, migrations)
            ? existing.MigrationsJson
            : JsonSerializer.Serialize(migrations, _migrationJsonOptions);
    }

    static List<EventTypeMigrationDefinition> MergeMigrations(IEnumerable<EventTypeMigrationDefinition> stored, IEnumerable<EventTypeMigrationDefinition> incoming)
    {
        var migrations = stored.ToDictionary(_ => (_.FromGeneration, _.ToGeneration));
        foreach (var migration in incoming)
        {
            migrations[(migration.FromGeneration, migration.ToGeneration)] = migration;
        }
        return migrations.Values.OrderBy(_ => _.FromGeneration.Value).ThenBy(_ => _.ToGeneration.Value).ToList();
    }

    static bool MigrationsEqual(List<EventTypeMigrationDefinition> stored, List<EventTypeMigrationDefinition> incoming)
    {
        if (stored.Count != incoming.Count)
        {
            return false;
        }
        var byEndpoint = stored.ToDictionary(_ => (_.FromGeneration, _.ToGeneration));
        return incoming.TrueForAll(migration => byEndpoint.TryGetValue((migration.FromGeneration, migration.ToGeneration), out var previous) &&
            JsonNode.DeepEquals(JsonSerializer.SerializeToNode(previous, _migrationJsonOptions), JsonSerializer.SerializeToNode(migration, _migrationJsonOptions)));
    }

    async Task<EventType?> GetSpecificEventType(EventTypeId eventTypeId)
    {
        await using var scope = await database.EventStore(eventStore);
        return await scope.DbContext.EventTypes.WhereExact(scope.DbContext, e => e.Id, eventTypeId).FirstOrDefaultAsync();
    }
}
