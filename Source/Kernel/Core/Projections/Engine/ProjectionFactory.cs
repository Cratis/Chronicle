// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Dynamic;
using System.Reactive.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Concepts.Projections.Json;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventTypes;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Projections.Engine.Expressions;
using Cratis.Chronicle.Projections.Engine.Expressions.EventValues;
using Cratis.Chronicle.Projections.Engine.Expressions.Keys;
using Cratis.Chronicle.Projections.Engine.Expressions.ReadModelProperties;
using Cratis.Chronicle.Projections.Engine.Graphs;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.EventTypes;
using Cratis.DependencyInjection;
using Cratis.Json;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Projections.Engine;

/// <summary>
/// Represents an implementation of <see cref="IProjectionFactory"/>.
/// </summary>
/// <remarks>
/// Initializes a new instance of the <see cref="ProjectionFactory"/> class.
/// </remarks>
/// <param name="propertyMapperExpressionResolvers"><see cref="IReadModelPropertyExpressionResolvers"/> for resolving expressions for properties.</param>
/// <param name="eventValueProviderExpressionResolvers"><see cref="IEventValueProviderExpressionResolvers"/> for resolving expressions for accessing values on events.</param>
/// <param name="keyExpressionResolvers"><see cref="IKeyExpressionResolvers"/> for resolving keys.</param>
/// <param name="expandoObjectConverter"><see cref="IExpandoObjectConverter"/> for converting to and from expando objects.</param>
/// <param name="keyResolvers"><see cref="IKeyResolvers"/> for resolving <see cref="Key"/>.</param>
/// <param name="storage"><see cref="IEventStoreNamespaceStorage"/> for accessing underlying storage for the specific namespace.</param>
/// <param name="logger">The logger.</param>
/// <param name="eventCompliance">Optional <see cref="IEventCompliance"/> for releasing stored join events before projecting them.</param>
/// <param name="eventGenerationRelease">The pinned-generation release boundary for stored key and join events.</param>
/// <param name="graphProjectionFactory">Optional <see cref="IGraphProjectionFactory"/> for projections that target a graph.</param>
/// <param name="contentDefaults">Optional <see cref="IEventContentDefaults"/> filling absent properties of events the projection reads from storage itself.</param>
/// <param name="schemaCache">The effective protection schema cache.</param>
/// <param name="typeFormats">Optional <see cref="ITypeFormats"/> for typing a join key to the read model property it is compared with.</param>
[Singleton]
public class ProjectionFactory(
    IReadModelPropertyExpressionResolvers propertyMapperExpressionResolvers,
    IEventValueProviderExpressionResolvers eventValueProviderExpressionResolvers,
    IKeyExpressionResolvers keyExpressionResolvers,
    IExpandoObjectConverter expandoObjectConverter,
    IKeyResolvers keyResolvers,
    IStorage storage,
    ILogger<ProjectionFactory> logger,
    IEventCompliance? eventCompliance = null,
    IEventGenerationRelease? eventGenerationRelease = null,
    IGraphProjectionFactory? graphProjectionFactory = null,
    IEventContentDefaults? contentDefaults = null,
    IEventTypeSchemaCache? schemaCache = null,
    ITypeFormats? typeFormats = null) : IProjectionFactory
{
    /// <summary>
    /// The versioned algorithm for complete, registration-metadata-independent definition content.
    /// </summary>
    internal const string DefinitionDigestAlgorithm = "definition-content-sha256/v1";

    /// <summary>
    /// Gets the serializer options that write a definition in full, with dictionaries in a form that does not depend on enumeration order.
    /// </summary>
    internal static readonly JsonSerializerOptions FingerprintOptions = new()
    {
        Converters =
        {
            new ConceptAsJsonConverterFactory(),
            new PropertyPathJsonConverter(),
            new PropertyPathChildrenDefinitionDictionaryJsonConverter(),
            new PropertyExpressionDictionaryConverter(),
            new FingerprintEventDefinitionsConverter<FromDefinition>(),
            new FingerprintEventDefinitionsConverter<JoinDefinition>(),
            new FingerprintEventDefinitionsConverter<RemovedWithDefinition>(),
            new FingerprintEventDefinitionsConverter<RemovedWithJoinDefinition>()
        }
    };

    static readonly TypeFormats _templateTypeFormats = new();

    readonly ProjectionPlanCache _plans = new();
    readonly IEventContentDefaults _contentDefaults = contentDefaults ?? new EventContentDefaults(new TypeFormats());
    readonly IEventTypeSchemaCache _schemaCache = schemaCache ?? new EventTypeSchemaCache(storage);
    readonly ITypeFormats _typeFormats = typeFormats ?? new TypeFormats();

    /// <summary>
    /// Gets the number of plans held, one per compiled projection however many namespaces run it.
    /// </summary>
    internal int CachedPlanCount => _plans.Count;

    /// <inheritdoc/>
    public async Task<IProjection> Create(EventStoreName eventStore, EventStoreNamespaceName @namespace, ProjectionDefinition definition, ReadModelDefinition readModelDefinition) =>
        await Create(eventStore, @namespace, await GetPlan(eventStore, definition, readModelDefinition));

    /// <inheritdoc/>
    public async Task<IProjection> Create(EventStoreName eventStore, EventStoreNamespaceName @namespace, ProjectionDefinition definition, ReadModelDefinition readModelDefinition, IEnumerable<EventTypeSchema> eventTypeSchemas)
    {
        ValidateReadModel(definition, readModelDefinition);
        var schemas = ParticipatingEventTypes.SchemasFor(definition, AsList(eventTypeSchemas));
        return await Create(eventStore, @namespace, CreatePlan(eventStore, definition, readModelDefinition, DefinitionFingerprintFor(definition), schemas));
    }

    /// <inheritdoc/>
    public async Task<IProjection> Create(EventStoreName eventStore, EventStoreNamespaceName @namespace, ProjectionPlan plan)
    {
        var definition = plan.Definition;
        var readModelDefinition = plan.ReadModel;
        if (FlatCompositeKeyDefinition.HasFlatKey(definition))
        {
            var sinkNamespace = definition.Scope == ProjectionScope.Global ? EventStoreNamespaceName.NotSet : @namespace;
            if (!storage.GetEventStore(eventStore).GetNamespace(sinkNamespace).Sinks.SupportsFlatCompositeKeys(readModelDefinition))
            {
                throw new FlatCompositeKeyNotSupported("The configured sink does not support flat composite keys.");
            }
        }

        if (definition.Graph is not null)
        {
            return graphProjectionFactory!.Create(definition, readModelDefinition, plan.Fingerprint, plan.Schemas);
        }

        var eventSequenceStorage = storage.GetEventStore(eventStore).GetNamespace(@namespace).GetEventSequence(definition.EventSequenceId);

        // Only a join that releases a stored event needs the schema of the generation it was stored at.
        var eventTypesStorage = eventCompliance is null && definition.GenerationDelivery != EventGenerationDelivery.Pinned ? null : storage.GetEventStore(eventStore).EventTypes;
        return await CreateFromSequence(eventStore, plan, eventSequenceStorage, eventTypesStorage);
    }

    /// <inheritdoc/>
    public void Evict(EventStoreName eventStore, ProjectionId id) => _plans.Remove(eventStore, id);

    /// <summary>
    /// Fingerprints a read model definition, content and schemas alike.
    /// </summary>
    /// <param name="definition">The <see cref="ReadModelDefinition"/>.</param>
    /// <returns>The fingerprint.</returns>
    internal static string ReadModelFingerprintFor(ReadModelDefinition definition)
    {
        var content = JsonSerializer.Serialize(definition with { Schemas = new Dictionary<ReadModelGeneration, JsonSchema>() }, FingerprintOptions) +
            string.Join(';', definition.Schemas.OrderBy(entry => entry.Key.Value).Select(entry => $"{entry.Key.Value}:{entry.Value.ToJson()}"));
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(content)));
    }

    /// <summary>
    /// Computes a stable fingerprint of pipeline-affecting rules, independent of dictionary ordering and registration metadata.
    /// </summary>
    /// <param name="definition">The projection definition.</param>
    /// <returns>The SHA-256 fingerprint.</returns>
    internal static string DefinitionFingerprintFor(ProjectionDefinition definition)
    {
        // Comparison discards transport metadata. Keep the model identity and initial state here:
        // unlike replay recommendations, pipeline reuse depends on both of them.
        var normalized = ProjectionDefinitionNormalization.ForComparison(definition, false) with
        {
            ReadModel = definition.ReadModel,
            InitialModelState = definition.InitialModelState
        };
        var canonical = Canonicalize(JsonSerializer.SerializeToNode(normalized, FingerprintOptions));
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonical!.ToJsonString())));
    }

    /// <summary>
    /// Computes the full definition content digest without registration metadata.
    /// This is not the pipeline-reuse fingerprint or a replay identity.
    /// </summary>
    /// <param name="definition">The original accepted definition.</param>
    /// <returns>The SHA-256 content digest.</returns>
    internal static ProjectionDefinitionDigest DefinitionDigestFor(ProjectionDefinition definition)
    {
        var normalized = definition with { LastUpdated = default, Version = default, HasLegacyStorageFields = false };
        var canonical = Canonicalize(JsonSerializer.SerializeToNode(normalized, FingerprintOptions));
        return new(Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonical!.ToJsonString()))));
    }

    /// <summary>
    /// Finds collection (array) read-model properties that AutoMap to nothing — a property Chronicle expects to
    /// fill by matching an event property of the same name, but for which no source event carries a matching
    /// property and no explicit mapping exists. Such a property silently projects as an empty collection.
    /// </summary>
    /// <param name="projectionDefinition">The <see cref="ProjectionDefinition"/> for the projection level being inspected.</param>
    /// <param name="currentReadModelSchema">The <see cref="JsonSchema"/> for the read model (or child) at this level.</param>
    /// <param name="autoMap">The effective <see cref="AutoMap"/> setting for this projection level.</param>
    /// <param name="noAutoMapProperties">Read model properties explicitly opted out of AutoMap.</param>
    /// <param name="eventTypeSchemas">The <see cref="EventTypeSchema">schemas</see> for the participating event types.</param>
    /// <returns>The collection properties that will always project empty; empty when everything maps.</returns>
    internal static IReadOnlyList<UnmappedCollectionProperty> FindUnmappedCollectionProperties(
        ProjectionDefinition projectionDefinition,
        JsonSchema currentReadModelSchema,
        AutoMap autoMap,
        IReadOnlySet<string> noAutoMapProperties,
        IEnumerable<EventTypeSchema> eventTypeSchemas)
        => UnmappedCollectionFinder.Find(projectionDefinition, currentReadModelSchema, new AutoMapSettings(autoMap, noAutoMapProperties), eventTypeSchemas);

    /// <summary>Combines explicit join mappings with matching event properties when AutoMap permits them.</summary>
    /// <param name="joinDefinition">The event-specific join definition.</param>
    /// <param name="currentReadModelSchema">The schema being projected into.</param>
    /// <param name="eventSchema">The joined event's schema, if available.</param>
    /// <param name="autoMap">The inherited automatic-mapping setting.</param>
    /// <param name="noAutoMapProperties">Properties excluded from automatic mapping.</param>
    /// <returns>The effective join property mappings.</returns>
    internal static List<KeyValuePair<PropertyPath, string>> GetMergedJoinProperties(JoinDefinition joinDefinition, JsonSchema currentReadModelSchema, JsonSchema? eventSchema, AutoMap autoMap, IReadOnlySet<string> noAutoMapProperties)
        => AutoMapMerging.MergeJoin(joinDefinition, currentReadModelSchema, eventSchema, new AutoMapSettings(autoMap, noAutoMapProperties));

    /// <summary>Combines explicit from mappings with matching event properties when AutoMap permits them.</summary>
    /// <param name="fromDefinition">The from definition.</param>
    /// <param name="currentReadModelSchema">The schema being projected into.</param>
    /// <param name="eventSchema">The event schema, if known.</param>
    /// <param name="autoMap">The effective AutoMap setting.</param>
    /// <param name="noAutoMapProperties">Properties excluded from automatic mapping.</param>
    /// <returns>The effective from property mappings.</returns>
    internal static List<KeyValuePair<PropertyPath, string>> GetMergedFromProperties(FromDefinition fromDefinition, JsonSchema currentReadModelSchema, JsonSchema? eventSchema, AutoMap autoMap, IReadOnlySet<string> noAutoMapProperties)
        => AutoMapMerging.MergeFrom(fromDefinition, currentReadModelSchema, eventSchema, new AutoMapSettings(autoMap, noAutoMapProperties));

    /// <summary>
    /// Creates an in-memory fold projection using only its event sequence and schemas.
    /// </summary>
    /// <param name="eventStore">The logical store name.</param>
    /// <param name="definition">The projection definition.</param>
    /// <param name="readModelDefinition">The target read model definition.</param>
    /// <param name="eventTypes">The fold's registered schemas.</param>
    /// <param name="sequence">The fold's isolated event sequence.</param>
    /// <returns>The compiled projection.</returns>
    internal async Task<IProjection> CreateForFold(EventStoreName eventStore, ProjectionDefinition definition, ReadModelDefinition readModelDefinition, IEventTypesStorage eventTypes, IEventSequenceStorage sequence)
    {
        ValidateReadModel(definition, readModelDefinition);
        var schemas = ParticipatingEventTypes.SchemasFor(definition, AsList(await eventTypes.GetLatestForAllEventTypes()));
        var plan = CreatePlan(eventStore, definition, readModelDefinition, DefinitionFingerprintFor(definition), schemas);
        return await CreateFromSequence(eventStore, plan, sequence, definition.GenerationDelivery == EventGenerationDelivery.Pinned ? eventTypes : null);
    }

    /// <summary>
    /// Gets the number of plans held for one projection.
    /// </summary>
    /// <param name="eventStore">The <see cref="EventStoreName"/> the projection belongs to.</param>
    /// <param name="id">The <see cref="ProjectionId"/> of the projection.</param>
    /// <returns>The number of plans.</returns>
    internal int CachedPlanCountFor(EventStoreName eventStore, ProjectionId id) => _plans.CountFor(eventStore, id);

    /// <summary>
    /// Gets the plan of a projection, the part of it that every namespace shares, compiling it when no valid one is held.
    /// </summary>
    /// <param name="eventStore">The <see cref="EventStoreName"/> the projection belongs to.</param>
    /// <param name="definition">The <see cref="ProjectionDefinition"/>.</param>
    /// <param name="readModelDefinition">The <see cref="ReadModelDefinition"/> the projection targets.</param>
    /// <returns>The shared <see cref="ProjectionPlan"/>.</returns>
    internal async Task<ProjectionPlan> GetPlan(EventStoreName eventStore, ProjectionDefinition definition, ReadModelDefinition readModelDefinition)
    {
        ValidateReadModel(definition, readModelDefinition);
        var fingerprint = DefinitionFingerprintFor(definition);
        var eventTypes = storage.GetEventStore(eventStore).EventTypes;
        return await _plans.GetOrCompile(
            eventStore,
            definition.Identifier,
            fingerprint,
            ReadModelFingerprintFor(readModelDefinition),
            await RevisionOf(eventTypes),
            async () => ParticipatingEventTypes.SchemasFor(definition, AsList(await eventTypes.GetLatestForAllEventTypes())),
            schemas => CreatePlan(eventStore, definition, readModelDefinition, fingerprint, schemas));
    }

    static string MappingValueExpression(string expression) =>
        SetOnceExpressionResolver.TryGetInnerExpression(expression, out var innerExpression) ? innerExpression : expression;

    static void ValidateEveryEventMappings(ProjectionDefinition definition)
    {
        if (definition.FromEvery.Properties.Values.Any(expression => TemplateExpression.IsTemplate(MappingValueExpression(expression))))
        {
            throw new InvalidTemplateExpression(TemplateExpression.EveryOrAllNotSupported);
        }

        foreach (var child in definition.Children.Values.Concat(definition.Nested?.Values ?? []))
        {
            ValidateEveryEventMappings(child);
        }
    }

    static void ValidateUpdateOnly(ProjectionDefinition definition)
    {
        var updateOnlyEventTypes = definition.From.Where(from => from.Value.UpdateOnly).Select(from => from.Key.Id).ToHashSet();
        if (definition.From.Any(from => from.Value.UpdateOnly &&
                (!string.IsNullOrEmpty(from.Value.ParentKey?.Value) || from.Key == definition.FromEventProperty?.Event)) ||
            (updateOnlyEventTypes.Count > 0 && definition.Graph is not null))
        {
            throw new UpdateOnlyIsOnlySupportedForRootFrom(definition.Identifier);
        }

        ValidateUpdateOnlyScope(definition, definition.Identifier, updateOnlyEventTypes, isRoot: true);
    }

    static void ValidateUpdateOnlyScope(ProjectionDefinition scope, ProjectionId projectionId, HashSet<EventTypeId> updateOnlyEventTypes, bool isRoot)
    {
        if ((!isRoot && scope.From.Values.Any(from => from.UpdateOnly)) ||
            (scope.FromDerivatives?.Any(derivatives => derivatives.From.UpdateOnly) ?? false) ||
            scope.Join.Keys.Concat(scope.RemovedWithJoin.Keys).Any(eventType => updateOnlyEventTypes.Contains(eventType.Id)))
        {
            throw new UpdateOnlyIsOnlySupportedForRootFrom(projectionId);
        }

        foreach (var child in scope.Children.Values.Concat(scope.Nested?.Values ?? []))
        {
            ValidateUpdateOnlyScope(child, projectionId, updateOnlyEventTypes, isRoot: false);
        }
    }

    static IReadOnlyList<EventTypeSchema> AsList(IEnumerable<EventTypeSchema> schemas) => schemas as IReadOnlyList<EventTypeSchema> ?? [.. schemas];

    static bool HasUnmatchedJoinFallback(ProjectionLevel level, HashSet<EventTypeId> keyedFromEventTypeIds, EventType eventType) =>
        !level.IsChild &&
        !level.IsNested &&
        level.Definition.SubscribesToAllEvents &&
        level.Definition.FromEvery.UnmatchedJoinFallback &&
        !keyedFromEventTypeIds.Contains(eventType.Id);

    static KeyResolver WithUnmatchedJoinFallback(KeyResolver joinKeyResolver, KeyResolver everyEventKeyResolver, PropertyPath joinOnProperty) =>
        async (eventSequenceStorage, sink, @event) =>
        {
            var result = await joinKeyResolver(eventSequenceStorage, sink, @event);
            if (result is not ResolvedKey resolved)
            {
                return result;
            }

            // The join writes under the value it was resolved with, so only a miss under the write's own predicate is a
            // miss. Only an opted-in projection asks; without the fallback the join resolves exactly as it always has.
            var joinValue = resolved.JoinKey ?? resolved.Key.Value;
            if (joinValue is not null && await sink.HasJoinMatch(joinOnProperty, joinValue))
            {
                return resolved with { JoinMatch = JoinMatch.Matched };
            }

            var everyEventKey = await everyEventKeyResolver(eventSequenceStorage, sink, @event);
            return everyEventKey is ResolvedKey fallback ? fallback with { JoinMatch = JoinMatch.UnmatchedWithFallback } : everyEventKey;
        };

    static async ValueTask<long?> RevisionOf(IEventTypesStorage eventTypes) =>
        eventTypes is EventTypeRegistry registry ? (await registry.GetSnapshot()).Revision : null;

    static void ValidateReadModel(ProjectionDefinition definition, ReadModelDefinition? readModelDefinition)
    {
        if (readModelDefinition?.Sink is null)
        {
            throw new ReadModels.ReadModelNotFound(definition.ReadModel);
        }

        readModelDefinition.Sink.EnsureReadModelSupported();
        if (FlatCompositeKeyDefinition.HasFlatKey(definition))
        {
            FlatCompositeKeyDefinition.Validate(definition, readModelDefinition);
        }
    }

    static JsonNode? Canonicalize(JsonNode? node) => node switch
    {
        JsonObject obj => new JsonObject(obj.OrderBy(pair => pair.Key, StringComparer.Ordinal)
            .Select(pair => KeyValuePair.Create(pair.Key, Canonicalize(pair.Value)))),
        JsonArray array => new JsonArray(array.Select(Canonicalize).ToArray()),
        null => null,
        _ => node.DeepClone()
    };

    static void SetParentOnAllChildProjections(Projection projection, IProjection[] childProjections)
    {
        foreach (var child in childProjections)
        {
            child.SetParent(projection);
        }
    }

    static async Task<EventTypeSchema> ResolvePinnedSchema(EventType pin, EventTypeSchema[] available, IEventTypesStorage eventTypesStorage)
    {
        var schema = available.SchemaFor(pin, EventGenerationDelivery.Pinned);
        if (schema is null)
        {
            if (!await eventTypesStorage.HasFor(pin.Id, pin.Generation))
            {
                throw new PinnedEventTypeGenerationUnavailable(pin);
            }

            schema = (await eventTypesStorage.GetFor([pin])).SchemaFor(pin, EventGenerationDelivery.Pinned);
        }

        return schema ?? throw new PinnedEventTypeGenerationUnavailable(pin);
    }

    static JsonSchemaProperty GetChildCollectionProperty(ProjectionId projectionId, ReadModelDefinition rootReadModel, JsonSchema currentReadModelSchema, PropertyPath childrenProperty)
    {
        // Resolve against the current child level, using the same casing compatibility as other schema paths.
        if (!currentReadModelSchema.Properties.TryGetValue(childrenProperty.LastSegment.Value, out var schemaProperty))
        {
            schemaProperty = currentReadModelSchema.GetSchemaPropertyForPropertyPath(new PropertyPath(childrenProperty.LastSegment.Value));
        }

        if (schemaProperty is null)
        {
            throw new MissingChildCollectionInReadModelSchema(
                projectionId,
                childrenProperty.Path,
                rootReadModel.Identifier,
                currentReadModelSchema.Properties.Keys);
        }

        return schemaProperty;
    }

    /// <summary>
    /// Answers whether a key expression is a constant rather than something read off the event.
    /// </summary>
    /// <param name="key">The <see cref="PropertyExpression"/> to consider.</param>
    /// <returns>True when the expression is a constant.</returns>
    /// <remarks>
    /// Asked of a parent key, because a constant names the parent document outright and therefore has no
    /// parent event behind it. Uses the same recognition that resolves the expression, so the two cannot
    /// drift apart.
    /// </remarks>
    static bool IsConstantExpression(PropertyExpression? key) =>
        key is not null && key.Value.Length != 0 && new ValueExpressionResolver().CanResolve(key.Value);

    static bool KeyConversionPreservesIdentity(IProjection projection, PropertyPath identifiedByProperty)
    {
        var schemaProperty = projection.TargetReadModelSchema.GetSchemaPropertyForPropertyPath(identifiedByProperty);

        // Missing properties default to string in EventValueKeyExpressionResolver. Only a plain string
        // without a format or schema composition is guaranteed not to normalize distinct source ids.
        return schemaProperty is null ||
            (schemaProperty.Type == JsonObjectType.String &&
             string.IsNullOrEmpty(schemaProperty.Format) &&
             !schemaProperty.HasReference &&
             schemaProperty.AllOf.Count == 0 &&
             schemaProperty.AnyOf.Count == 0 &&
             schemaProperty.OneOf.Count == 0);
    }

    static ExpandoObject GetInitialState(IExpandoObjectConverter expandoObjectConverter, ProjectionDefinition projectionDefinition, JsonSchema readModelSchema) =>
        projectionDefinition.InitialModelState.ToJsonObject() is { Count: > 0 } initialModelState
            ? expandoObjectConverter.ToExpandoObject(initialModelState, readModelSchema)
            : CreateInitialState(readModelSchema);

    static ExpandoObject CreateInitialState(JsonSchema readModelSchema)
    {
        var initialState = new ExpandoObject();
        var stateDict = (IDictionary<string, object?>)initialState;

        foreach (var collection in readModelSchema.Properties.Values.Where(_ => _.IsArray))
        {
            stateDict[collection.Name] = new List<object>();
        }

        return initialState;
    }

    static void SetupRemovedWith(ProjectionLevel level)
    {
        var projection = level.Projection;
        foreach (var (eventType, _) in level.Definition.RemovedWith)
        {
            var observable = projection.Event
                    .WhereEventTypeEquals(eventType, projection.GenerationDelivery);
            if (level.IsChild)
            {
                projection.Subscriptions.Add(
                    observable.RemoveChild(
                        level.AccessorPath,
                        level.IdentifiedBy).Subscribe());
            }
            else
            {
                projection.Subscriptions.Add(observable.Remove().Subscribe());
            }
        }
    }

    static void ProjectJoined(ProjectionLevel level, IObservable<ProjectionEventContext> joinObservable, IReadOnlyList<PropertyMapper<AppendedEvent, ExpandoObject>> propertyMappers)
    {
        var projection = level.Projection;
        if (level.IsNested)
        {
            projection.Subscriptions.Add(joinObservable.ProjectNested(propertyMappers).Subscribe());
        }
        else
        {
            joinObservable.Project(level.AccessorPath, level.IdentifiedBy, propertyMappers, subscriptions: projection.Subscriptions);
        }
    }

    static KeyValuePair<EventType, JoinDefinition>[] FindJoinExpressions(ProjectionLevel level, SubscriptionContext context, FromRegistration registration)
    {
        // A join's `on` column can be populated by AutoMap (a name-matched foreign key) rather than an explicit From
        // mapping, so match against the AutoMap-merged From properties — the same set SetupFromDefinition projects with —
        // not the raw fromDefinition.Properties. Otherwise a join on an AutoMapped column never gets its row-creation-time
        // backfill (ResolveJoin) wired, and only backfills when the join-source event arrives later — leaving the joined
        // values empty whenever the join source already exists at the time the row is created (the common production order).
        var autoMap = level.AutoMapSettings;
        var joins = level.Definition.Join;
        var mergedFromProperties = GetMergedFromProperties(registration.Definition, level.Schema, context.EventTypeSchemas.SchemaFor(registration.EventType, level.Projection.GenerationDelivery)?.Schema, autoMap.AutoMap, autoMap.NoAutoMapProperties);
        var joinExpressions = level.IsChild && !level.IsNested
            ? joins.Where(join => join.Value.On == level.IdentifiedBy).ToArray()
            : joins.Where(join => mergedFromProperties.Exists(from => join.Value.On == from.Key)).ToArray();

        // Include join expressions that join on the id property
        var currentReadModelSchema = level.Schema;
        var keyPropertyName = currentReadModelSchema.HasKeyProperty() ? currentReadModelSchema.GetKeyProperty().Name : currentReadModelSchema.GetLikelyKeyPropertyName();
        if (keyPropertyName is not null)
        {
            joinExpressions = [.. joinExpressions, .. joins.Where(join => join.Value.On == keyPropertyName).ExceptBy(joinExpressions.Select(join => join.Key), join => join.Key)];
        }

        return joinExpressions;
    }

    static JsonSchemaProperty ResolveStaticSchemaProperty(Projection projection, PropertyPath propertyPath)
    {
        var schemaProperty = projection.TargetReadModelSchema.GetSchemaPropertyForPropertyPath(propertyPath);
        if (propertyPath.LastSegment is ThisAccessor)
        {
            return new JsonSchemaProperty
            {
                Type = projection.TargetReadModelSchema.Type,
                Format = projection.TargetReadModelSchema.Format
            };
        }

        schemaProperty ??= projection.TargetReadModelSchema.GetSchemaPropertyForPropertyPath(new PropertyPath(propertyPath.LastSegment.Value));

        return schemaProperty ?? new JsonSchemaProperty
        {
            Type = JsonObjectType.None
        };
    }

    static bool CanMarkAsDynamic(JsonSchema schema) =>
        schema.Type == JsonObjectType.None || (schema.Type == JsonObjectType.Object && schema.Properties.Count == 0);

    static void MarkBasePropertyAsDynamic(Projection projection, PropertyPath propertyPath, string propertyPathString)
    {
        // Extract the base property name (before .$)
        var dynamicKeyIndex = propertyPathString.IndexOf(".$", StringComparison.Ordinal);
        var basePropertyPath = propertyPathString[..dynamicKeyIndex];

        // Get or create the schema property for the base property and mark it as dynamic
        var baseSchema = projection.TargetReadModelSchema.GetSchemaPropertyForPropertyPath(new PropertyPath(basePropertyPath));

        // If baseSchema is null, the property doesn't exist yet and will be created as dynamic.
        if (baseSchema is null)
        {
            return;
        }

        var actualSchema = baseSchema.ActualTypeSchema;
        if (actualSchema.IsDynamic())
        {
            return;
        }

        // An empty object schema is safe to mark as dynamic, as is one whose type is not yet determined.
        if (CanMarkAsDynamic(actualSchema))
        {
            actualSchema.MarkAsDynamic();
            return;
        }

        // Property exists and has a concrete, non-dynamic schema - a dynamic key segment is not valid here.
        throw new DynamicPropertyPathOnNonDynamicProperty(propertyPath, basePropertyPath);
    }

    static void ValidateEventContentKey(PropertyPath propertyPath, EventType? eventType, JsonSchema? eventSchema)
    {
        var marker = $".{Concepts.WellKnownExpressions.EventContent}.";
        var markerIndex = propertyPath.Path.IndexOf(marker, StringComparison.Ordinal);
        if (markerIndex < 0 || !HasDeclaredProperties(eventSchema) || eventType is null)
        {
            return;
        }

        var keyPath = new PropertyPath(propertyPath.Path[(markerIndex + marker.Length)..]);
        if (!EventSchemaHasExactPropertyPath(eventSchema, keyPath))
        {
            throw new EventContentKeyNotInEvent(propertyPath, eventType, keyPath);
        }
    }

    static bool HasDeclaredProperties([NotNullWhen(true)] JsonSchema? schema) => schema?.GetFlattenedProperties().Any() == true;

    /// <summary>
    /// Check that every segment of a path names a property of the event schema exactly as written.
    /// </summary>
    /// <remarks>
    /// The key is read from the event content with the names compared exactly, so a key path that only matches the
    /// schema when ignoring case would never resolve a key - refuse it when registering instead.
    /// </remarks>
    /// <param name="eventSchema">The schema of the event type.</param>
    /// <param name="keyPath">The key path within the event content.</param>
    /// <returns>True when the event schema has the path.</returns>
    static bool EventSchemaHasExactPropertyPath(JsonSchema eventSchema, PropertyPath keyPath)
    {
        var schema = eventSchema;
        foreach (var segment in keyPath.Segments)
        {
            var schemaProperty = schema?.GetFlattenedProperties().FirstOrDefault(_ => _.Name.Equals(segment.Value, StringComparison.Ordinal));
            if (schemaProperty is null)
            {
                return false;
            }

            schema = schemaProperty.ActualTypeSchema;
        }

        return true;
    }

    static JsonSchemaProperty ResolveDynamicValueSchemaProperty(Projection projection, string propertyPathString, string expression)
    {
        // Arithmetic under a dynamic key has always worked on int64 values, whatever the dictionary declares - keep it
        // that way so existing projections keep producing the same values. Only plain and set-once values follow the
        // dictionary's declared value type.
        if (IsArithmeticExpression(expression))
        {
            return new JsonSchemaProperty { Type = JsonObjectType.Integer, Format = "int64" };
        }

        var basePropertyPath = propertyPathString[..propertyPathString.IndexOf(".$", StringComparison.Ordinal)];
        var baseSchema = projection.TargetReadModelSchema.GetSchemaPropertyForPropertyPath(new PropertyPath(basePropertyPath));
        if (baseSchema?.ActualTypeSchema.AdditionalPropertiesSchema?.ActualSchema is { } valueSchema && IsTypedValueSchema(valueSchema))
        {
            var valueSchemaProperty = new JsonSchemaProperty
            {
                Type = valueSchema.Type,
                Format = valueSchema.Format,
                Item = valueSchema.Item
            };
            foreach (var property in valueSchema.GetFlattenedProperties())
            {
                valueSchemaProperty.Properties[property.Name] = property;
            }

            return valueSchemaProperty;
        }

        return new JsonSchemaProperty { Type = JsonObjectType.None };
    }

    static bool IsTypedValueSchema(JsonSchema valueSchema) =>
        valueSchema.Type != JsonObjectType.None || valueSchema.Format is not null;

    static ChildrenOrdering? ChildrenOrderingFor(ProjectionLevel level) =>
        level.IsChild && !level.IsNested && level.Definition is ChildrenDefinition children ? children.Ordering : null;

    static bool IsArithmeticExpression(string expression) =>
        expression.StartsWith(Concepts.WellKnownExpressions.Add, StringComparison.Ordinal) ||
        expression.StartsWith(Concepts.WellKnownExpressions.Subtract, StringComparison.Ordinal) ||
        expression.StartsWith(Concepts.WellKnownExpressions.Increment, StringComparison.Ordinal) ||
        expression.StartsWith(Concepts.WellKnownExpressions.Decrement, StringComparison.Ordinal) ||
        expression.StartsWith(Concepts.WellKnownExpressions.Count, StringComparison.Ordinal);

    /// <summary>
    /// Gets the operations contributed by derivative and from-event-property registrations. A parent derives ChildrenAffected from its
    /// children's entries, so an event type a child handles only that way must be in the child's map.
    /// </summary>
    /// <param name="projectionDefinition">The <see cref="ProjectionDefinition"/> to inspect.</param>
    /// <returns>The event types with their operation.</returns>
    static IEnumerable<(EventType EventType, ProjectionOperationType Op)> GetDerivativeAndEventPropertyOperations(ProjectionDefinition projectionDefinition)
    {
        var derivatives = projectionDefinition.FromDerivatives?.SelectMany(_ => _.EventTypes).Select(_ => (EventType: _, Op: ProjectionOperationType.From)) ?? [];
        return projectionDefinition.FromEventProperty is null
            ? derivatives
            : derivatives.Concat([(EventType: projectionDefinition.FromEventProperty.Event, Op: ProjectionOperationType.From)]);
    }

    async Task<IProjection> CreateFromSequence(EventStoreName eventStore, ProjectionPlan plan, IEventSequenceStorage eventSequenceStorage, IEventTypesStorage? eventTypesStorage)
    {
        var definition = plan.Definition;
        var readModelDefinition = plan.ReadModel;
        var projection = (Projection)await CreateProjectionFrom(
            eventStore,
            new(plan, eventSequenceStorage, eventTypesStorage, plan.Schemas, readModelDefinition),
            new(definition, readModelDefinition.GetTargetSchema(), PropertyPath.Root, PropertyPath.Root),
            ProjectionPath.GetRootFor(definition.Identifier),
            false);
        WarnUnsupportedRootJoinKey(projection, definition);
        projection.DefinitionFingerprint = plan.Fingerprint;
        return projection;
    }

    ProjectionPlan CreatePlan(EventStoreName eventStore, ProjectionDefinition definition, ReadModelDefinition readModelDefinition, string fingerprint, IReadOnlyList<EventTypeSchema> schemas)
    {
        ValidateUpdateOnly(definition);
        var readModelFingerprint = ReadModelFingerprintFor(readModelDefinition);
        if (definition.Graph is not null)
        {
            if (definition.GenerationDelivery == EventGenerationDelivery.Pinned || graphProjectionFactory is null)
            {
                throw new EventGenerationDeliveryNotSupported();
            }

            return new(eventStore, definition, readModelDefinition, fingerprint, readModelFingerprint, schemas);
        }

        ValidateEveryEventMappings(definition);
        ProjectionGenerationDeliveryValidation.Validate(definition);
        if (definition.GenerationDelivery == EventGenerationDelivery.Pinned &&
            (eventGenerationRelease is null || definition.SubscribesToAllEvents))
        {
            throw new EventGenerationDeliveryNotSupported();
        }

        var rewrittenEventTypes = new List<EventType>();
        definition = LegacyEventSourceIdKeys.Normalize(definition, schemas, rewrittenEventTypes);
        foreach (var eventType in rewrittenEventTypes.Distinct())
        {
            LegacyEventSourceIdKeys.LogRewritten(logger, definition.Identifier.Value, eventType.Id.Value);
        }

        var normalizedDefinition = LegacyChildEveryEventMappings.Normalize(definition, readModelDefinition.GetTargetSchema());
        foreach (var property in definition.FromEvery.Properties.Keys.Except(normalizedDefinition.FromEvery.Properties.Keys))
        {
            LegacyChildEveryEventMappings.LogMoved(logger, definition.Identifier.Value, property.Path);
        }

        return new(eventStore, normalizedDefinition, readModelDefinition, fingerprint, readModelFingerprint, schemas);
    }

    void SetupRemovedWithJoin(ProjectionLevel level)
    {
        var projection = level.Projection;
        if (level.AccessorPath.IsRoot)
        {
            if (level.Definition.RemovedWithJoin.Count > 0)
            {
                logger.RootRemovalViaJoinNotSupported(projection.Identifier.Value);
            }

            return;
        }

        foreach (var (eventType, _) in level.Definition.RemovedWithJoin)
        {
            projection.Subscriptions.Add(
                projection.Event
                       .WhereEventTypeEquals(eventType, projection.GenerationDelivery)
                       .RemoveChildFromAll(
                           level.AccessorPath,
                           level.IdentifiedBy).Subscribe());
        }
    }

    async Task<IProjection> CreateProjectionFrom(EventStoreName eventStore, SubscriptionContext context, ProjectionTarget target, ProjectionPath path, bool isChild)
    {
        var pinnedSchemas = context.Plan.PinnedSchemas;
        async Task<AppendedEvent> ReleaseStoredEvent(EventType pin, AppendedEvent storedEvent) =>
            (await eventGenerationRelease!.Release(eventStore, [pin], pinnedSchemas, [storedEvent])).Single();

        // Fill the stored generation using current protection, even when its own schema predates classification.
        var storedSchemas = new ConcurrentDictionary<EventType, EventTypeSchema>();
        async Task<AppendedEvent> FillStoredEvent(AppendedEvent storedEvent)
        {
            var storedType = storedEvent.Context.EventType;
            if (!storedSchemas.TryGetValue(storedType, out var schema))
            {
                await storage.GetEventStore(eventStore).EventTypes.EnsureSchemasFor(storedSchemas, [storedEvent]);
                if (!storedSchemas.TryGetValue(storedType, out schema))
                {
                    return storedEvent;
                }
            }

            var effective = await _schemaCache.GetProtectionSchemaFor(eventStore, storedType.Id, storedType.Generation, schema.Schema);
            return _contentDefaults.Fill(storedEvent, effective);
        }

        // Phase 1: Create the projection structure with all parent-child relationships
        var (projection, childProjections, actualIdentifiedByProperty) = await CreateProjectionStructure(
            context,
            target.Definition.Identifier,
            target,
            path,
            target.Definition.GenerationDelivery,
            target.Definition.GenerationDelivery == EventGenerationDelivery.Pinned ? ReleaseStoredEvent : (_, storedEvent) => FillStoredEvent(storedEvent),
            storedEvent => ReleaseCompatibilityJoinEvent(context, storedEvent));

        // Phase 2: Resolve events for all projections now that parent relationships are established
        ResolveEventsRecursively(projection, childProjections, target.Definition, actualIdentifiedByProperty, isChild);

        if (target.Definition.GenerationDelivery == EventGenerationDelivery.Pinned)
        {
            var available = context.EventTypeSchemas.ToArray();
            foreach (var pin in projection.EventTypes.Distinct())
            {
                // The plan keeps what it resolved, so the next namespace to run it does not read the schema again.
                if (!pinnedSchemas.ContainsKey(pin))
                {
                    pinnedSchemas[pin] = await ResolvePinnedSchema(pin, available, context.EventTypesStorage!);
                }
            }

            context = context with { EventTypeSchemas = pinnedSchemas.Values.ToArray() };
        }

        // Phase 3: Setup subscriptions for all projections (root and children)
        var level = new ProjectionLevel(projection, target with { IdentifiedBy = actualIdentifiedByProperty }, isChild);
        SetupSubscriptionsRecursively(level, childProjections, context);

        return projection;
    }

    void SetupSubscriptionsRecursively(ProjectionLevel level, IProjection[] childProjections, SubscriptionContext context)
    {
        // First setup subscriptions for all children (depth-first)
        foreach (var childEntry in level.Definition.Children.Zip(childProjections, (kvp, child) => (kvp, child)))
        {
            if (childEntry.child is Projection childProjection)
            {
                SetupChildSubscriptions(level, childEntry.kvp, childProjection, context);
            }
        }

        // Then setup subscriptions for the current projection
        SetupFromEventPropertyAndJoins(level, context);
    }

    void SetupChildSubscriptions(ProjectionLevel level, KeyValuePair<PropertyPath, ChildrenDefinition> childEntry, Projection childProjection, SubscriptionContext context)
    {
        var childDefinition = childEntry.Value;
        var childIdentifiedBy = childDefinition.IdentifiedBy.IsRoot
            ? childProjection.IdentifiedByProperty
            : childDefinition.IdentifiedBy;
        var childrenProperty = GetChildCollectionProperty(level.Projection.Identifier, context.RootReadModel, level.Schema, childEntry.Key);
        var childSchema = childrenProperty.Item?.ActualSchema ?? level.Schema;

        SetupSubscriptionsRecursively(
            new ProjectionLevel(childProjection, new(childDefinition, childSchema, childProjection.ChildrenPropertyPath, childIdentifiedBy), true),
            childProjection.ChildProjections.ToArray(),
            context);
    }

    void SetupNestedSubscriptions(ProjectionLevel level, SubscriptionContext context)
    {
        var nested = level.Definition.Nested;
        if (nested is null || nested.Count == 0)
        {
            return;
        }

        foreach (var kvp in nested)
        {
            SetupNestedEntry(level, context, kvp.Key, kvp.Value);
        }
    }

    void SetupNestedEntry(ProjectionLevel level, SubscriptionContext context, PropertyPath nestedKey, ChildrenDefinition nestedDefinition)
    {
        var projection = level.Projection;
        var nestedPropertyPath = level.AccessorPath.IsRoot ? nestedKey : level.AccessorPath + nestedKey;
        LogUnsupportedNestedDefinitions(projection, nestedDefinition, nestedPropertyPath);

        var nestedSchema = level.Schema.Properties.TryGetValue(nestedKey.LastSegment.Value, out var schemaProp)
            ? schemaProp.ActualSchema ?? level.Schema
            : level.Schema;
        var propertyMappersForEveryEventType = nestedDefinition.FromEvery.Properties.Select(p => ResolveEveryEventPropertyMapper(projection, nestedPropertyPath + p.Key, p.Value)).ToList();
        var everyEventMappers = new EveryEventMappers(propertyMappersForEveryEventType);

        // Resolve mappings against the scalar object's schema and its own AutoMap exclusions.
        var nestedNoAutoMapProperties = (nestedDefinition.NoAutoMapProperties ?? [])
            .Select(_ => _.LastSegment.Value)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var nestedAutoMap = nestedDefinition.AutoMap == AutoMap.Inherit ? projection.AutoMap : nestedDefinition.AutoMap;
        var nestedLevel = new ProjectionLevel(
            projection,
            new(nestedDefinition, nestedSchema, nestedPropertyPath, level.IdentifiedBy),
            level.IsChild,
            IsNested: true,
            NestedAutoMap: new(nestedAutoMap, nestedNoAutoMapProperties),
            Owner: level.IsNested ? level.Owner : level);

        SetupNestedFromSubscriptions(nestedLevel, context, everyEventMappers);

        if (projection.HasParent)
        {
            SetupNestedJoinsBeneathChildren(nestedLevel, context, everyEventMappers);
            SetupNestedJoinBackfillFromChild(nestedLevel, context);
        }
        else
        {
            SetupJoinSubscriptions(nestedLevel, context, everyEventMappers, nestedDefinition.From.Keys.Select(_ => _.Id).ToHashSet());
        }

        foreach (var (eventType, _) in nestedDefinition.RemovedWith)
        {
            projection.Subscriptions.Add(
                projection.Event
                    .WhereEventTypeEquals(eventType, projection.GenerationDelivery)
                    .ClearNested(nestedPropertyPath).Subscribe());
        }

        // Recursively set up nested objects within this nested object
        SetupNestedSubscriptions(nestedLevel, context);
    }

    void LogUnsupportedNestedDefinitions(Projection projection, ChildrenDefinition nestedDefinition, PropertyPath nestedPropertyPath)
    {
        if (nestedDefinition.Children.Count > 0)
        {
            logger.NestedChildrenNotSupported(projection.Identifier.Value, nestedPropertyPath.Path);
        }
        if (nestedDefinition.RemovedWithJoin.Count > 0)
        {
            logger.NestedRemovalViaJoinNotSupported(projection.Identifier.Value, nestedPropertyPath.Path);
        }
    }

    void SetupNestedJoinsBeneathChildren(ProjectionLevel level, SubscriptionContext context, EveryEventMappers everyEventMappers)
    {
        // A join source can match a nested object in several children, of several roots. SaveChanges finds the roots
        // holding a child whose nested on-property equals the join key, and maps every such child by its own identifier.
        var projection = level.Projection;
        var autoMap = level.AutoMapSettings;
        foreach (var (eventType, joinDefinition) in level.Definition.Join)
        {
            var eventSchema = context.EventTypeSchemas.SchemaFor(eventType, projection.GenerationDelivery)?.Schema;
            var mergedJoinProperties = GetMergedJoinProperties(joinDefinition, level.Schema, eventSchema, autoMap.AutoMap, autoMap.NoAutoMapProperties);
            var propertyMappers = mergedJoinProperties.ConvertAll(kvp => ResolvePropertyMapper(projection, level.AccessorPath + kvp.Key, kvp.Value, eventType, eventSchema));
            propertyMappers.AddRange(everyEventMappers.ClaimFor(eventType.Id));
            var mappings = new ChildJoinMappings(projection, projection, propertyMappers)
            {
                ResolveTarget = NestedJoinTarget(level, joinDefinition)
            };
            projection.Subscriptions.Add(projection.Event
                .WhereEventTypeEquals(eventType, projection.GenerationDelivery)
                .Subscribe(eventContext => eventContext.ChildJoinMappings.Add(mappings)));
        }
    }

    Func<AppendedEvent, (ArrayIndexer? Target, UnresolvableKey? Failure)> NestedJoinTarget(ProjectionLevel level, JoinDefinition joinDefinition)
    {
        // Each join carries its own target: an event type has one key resolver per projection, so two nested joins on
        // the same event would otherwise share the first join's on-property. The key is typed to the nested
        // on-property, as stored children hold it, so an untyped event source id still matches a Guid property.
        var projection = level.Projection;
        var onPropertyInChild = PropertyPath.CreateFrom([.. (level.AccessorPath + joinDefinition.On).Segments.Skip(projection.ChildrenPropertyPath.Segments.Count())]);
        var targetType = level.Schema.GetTargetTypeForPropertyPath(joinDefinition.On, _typeFormats);
        var keyProvider = GetRootJoinKeyValueProvider(joinDefinition.Key);
        return @event =>
        {
            var suppliedKey = keyProvider?.Invoke(@event);
            var key = KeyValueProviders.CheckTemporalKey(targetType, suppliedKey, joinDefinition.Key.Value) ?? EventValueProviders.EventSourceId(@event);
            if (key is UnresolvableKey failure) return (null, failure);
            return key is null ? (null, null) : (new ArrayIndexer(projection.ChildrenPropertyPath, onPropertyInChild, ToTargetType(targetType, key)), null);
        };

        static object ToTargetType(Type? targetType, object key)
        {
            if (targetType is null)
            {
                return key;
            }

            try
            {
                return DecimalValues.ConvertTo(targetType, key);
            }
            catch (Exception exception) when (exception is InvalidCastException or FormatException or OverflowException or ArgumentException)
            {
                // A key that is not of the property's type cannot match a stored child either way; keep it as it is.
                return key;
            }
        }
    }

    void SetupNestedJoinBackfillFromChild(ProjectionLevel nestedLevel, SubscriptionContext context)
    {
        // A child's own from can set the on-property of a nested object at any depth directly. Backfill the joined
        // values from it as the nested block's own from does, unless that from already sets the on-property for the
        // same event.
        if (nestedLevel.Owner is not { } childLevel)
        {
            return;
        }

        var projection = childLevel.Projection;
        var nestedPathInChild = PropertyPath.CreateFrom([.. nestedLevel.AccessorPath.Segments.Skip(childLevel.AccessorPath.Segments.Count())]);
        var nestedAutoMap = nestedLevel.AutoMapSettings;
        foreach (var (eventType, fromDefinition) in childLevel.Definition.From.Where(_ => _.Key != childLevel.Definition.FromEventProperty?.Event))
        {
            var eventSchema = context.EventTypeSchemas.SchemaFor(eventType, projection.GenerationDelivery)?.Schema;
            var childProperties = GetMergedFromProperties(fromDefinition, childLevel.Schema, eventSchema, projection.AutoMap, projection.NoAutoMapProperties);
            var nestedProperties = nestedLevel.Definition.From.TryGetValue(eventType, out var nestedFrom)
                ? GetMergedFromProperties(nestedFrom, nestedLevel.Schema, eventSchema, nestedAutoMap.AutoMap, nestedAutoMap.NoAutoMapProperties)
                : [];
            var joins = nestedLevel.Definition.Join.Where(join =>
                childProperties.Exists(property => property.Key == nestedPathInChild + join.Value.On) &&
                !nestedProperties.Exists(property => property.Key == join.Value.On));
            foreach (var join in joins)
            {
                SetupResolvedJoin(nestedLevel, context, projection.Event.WhereEventTypeEquals(eventType, projection.GenerationDelivery), join);
            }
        }
    }

    void SetupNestedFromSubscriptions(ProjectionLevel level, SubscriptionContext context, EveryEventMappers everyEventMappers)
    {
        var projection = level.Projection;
        var autoMap = level.AutoMapSettings;
        foreach (var (eventType, fromDefinition) in level.Definition.From)
        {
            var matchingSchema = context.EventTypeSchemas.SchemaFor(eventType, projection.GenerationDelivery);
            var mergedProperties = GetMergedFromProperties(fromDefinition, level.Schema, matchingSchema?.Schema, autoMap.AutoMap, autoMap.NoAutoMapProperties);
            var propertyMappers = mergedProperties.ConvertAll(p => ResolvePropertyMapper(projection, level.AccessorPath + p.Key, p.Value, eventType, matchingSchema?.Schema));
            propertyMappers.AddRange(everyEventMappers.ClaimFor(eventType.Id));

            var fromObservable = projection.Event.WhereEventTypeEquals(eventType, projection.GenerationDelivery);
            projection.Subscriptions.Add(fromObservable.ProjectNested(propertyMappers).Subscribe());
            SetupJoinsForFromDefinition(level, context, new(new(fromDefinition, eventType), fromObservable));
        }
    }

    async Task<(Projection Projection, IProjection[] ChildProjections, PropertyPath ActualIdentifiedByProperty)> CreateProjectionStructure(
        SubscriptionContext context,
        ProjectionId projectionId,
        ProjectionTarget target,
        ProjectionPath path,
        EventGenerationDelivery generationDelivery,
        Func<EventType, AppendedEvent, Task<AppendedEvent>>? releaseStoredEvent,
        Func<AppendedEvent, Task<AppendedEvent>> releaseCompatibilityEvent)
    {
        var (projectionDefinition, currentReadModelSchema, childrenAccessorProperty, identifiedByProperty) = target;
        var rootReadModel = context.RootReadModel;
        var schema = rootReadModel.GetSchemaForLatestGeneration();
        var hasIdProperty = schema.HasKeyProperty();
        var actualIdentifiedByProperty = identifiedByProperty.IsRoot && hasIdProperty ? new PropertyPath(schema.GetKeyProperty().Name) : identifiedByProperty;

        // Create child projection structures first (without resolving events)
        var childProjectionTasks = projectionDefinition.Children.Select(async kvp =>
        {
            var childrenProperty = GetChildCollectionProperty(projectionId, rootReadModel, currentReadModelSchema, kvp.Key);
            ChildrenOrderingValidation.Validate(projectionId, kvp.Key, kvp.Value.Ordering, childrenProperty.Item?.ActualSchema);
            return await CreateProjectionStructure(
                context,
                projectionId,
                new(kvp.Value, childrenProperty.Item?.ActualSchema ?? currentReadModelSchema, childrenAccessorProperty.AddArrayIndex(kvp.Key), kvp.Value.IdentifiedBy),
                $"{path} -> ChildrenAt({kvp.Key.Path})",
                generationDelivery,
                releaseStoredEvent,
                releaseCompatibilityEvent);
        });

        var childResults = await Task.WhenAll(childProjectionTasks.ToArray());
        var childProjections = childResults.Select(r => r.Projection).Cast<IProjection>().ToArray();
        var initialState = GetInitialState(expandoObjectConverter, projectionDefinition, currentReadModelSchema);

        var noAutoMapProperties = (projectionDefinition.NoAutoMapProperties ?? [])
            .Select(_ => _.LastSegment.Value)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var projection = new Projection(
            projectionDefinition.EventSequenceId,
            projectionId,
            initialState,
            path,
            childrenAccessorProperty,
            actualIdentifiedByProperty,
            rootReadModel,
            currentReadModelSchema,
            projectionDefinition.IsRewindable,
            projectionDefinition.AutoMap,
            noAutoMapProperties,
            childProjections,
            projectionDefinition.SubscribesToAllEvents,
            projectionDefinition.SubscribesToAllEvents ? keyResolvers.FromEventSourceId : null,
            projectionDefinition.Scope)
        {
            GenerationDelivery = generationDelivery,
            IsVariant = projectionDefinition.IsVariant,
            ReleaseStoredEvent = releaseStoredEvent,
            ReleaseCompatibilityFutureEvent = releaseCompatibilityEvent,
            DateTimes = context.Plan.DateTimes,
            FencedGlobalDefinitionIneligibility = FencedGlobalEligibility.ReasonFor(projectionDefinition)
        };

        // Set parent relationships immediately after creation
        // This ensures children have their Parent set before any event resolution
        SetParentOnAllChildProjections(projection, childProjections);

        return (projection, childProjections, actualIdentifiedByProperty);
    }

    void ResolveEventsRecursively(Projection projection, IProjection[] childProjections, ProjectionDefinition projectionDefinition, PropertyPath actualIdentifiedByProperty, bool isChild)
    {
        // First resolve events for all children (depth-first)
        // At this point, all children already have their Parent set
        foreach (var childEntry in projectionDefinition.Children.Zip(childProjections, (kvp, child) => (kvp, child)))
        {
            if (childEntry.child is Projection childProjection)
            {
                var childDefinition = childEntry.kvp.Value;
                var childIdentifiedBy = childDefinition.IdentifiedBy.IsRoot
                    ? childProjection.IdentifiedByProperty
                    : childDefinition.IdentifiedBy;

                ResolveEventsRecursively(
                    childProjection,
                    childProjection.ChildProjections.ToArray(),
                    childDefinition,
                    childIdentifiedBy,
                    true);
            }
        }

        // Then resolve events for the current projection
        ResolveEventsForProjection(projection, childProjections, projectionDefinition, actualIdentifiedByProperty, isChild);
    }

    void SetupFromEventPropertyAndJoins(ProjectionLevel level, SubscriptionContext context)
    {
        var projection = level.Projection;
        var projectionDefinition = level.Definition;

        SetupFromEventProperty(level, context);

        // Resolved eagerly, not lazily, so that a dynamic property path is validated (and any
        // DynamicPropertyPathOnNonDynamicProperty raised) at projection-creation time, regardless of whether the
        // projection has any per-event-type `from` block to piggyback the enumeration on - an `all`-only
        // projection has none.
        var propertyMappersForEveryEventType = projectionDefinition.FromEvery.Properties.Select(kvp => ResolveEveryEventPropertyMapper(projection, level.AccessorPath + kvp.Key, kvp.Value)).ToList();
        var everyEventMappers = new EveryEventMappers(propertyMappersForEveryEventType);

        // Older clients also emitted an ordinary From for a value child. Only the value path should handle that event.
        foreach (var (eventType, fromDefinition) in projectionDefinition.From.Where(_ => _.Key != projectionDefinition.FromEventProperty?.Event))
        {
            SetupFromWithJoins(level, context, new(fromDefinition, eventType), everyEventMappers.ClaimFor(eventType.Id));
        }

        SetupAllEventsSubscription(level, propertyMappersForEveryEventType);

        SetupRemovedWith(level);
        SetupRemovedWithJoin(level);
        SetupNestedSubscriptions(level, context);

        foreach (var derivative in projectionDefinition.FromDerivatives ?? [])
        {
            foreach (var eventType in derivative.EventTypes)
            {
                SetupFromWithJoins(level, context, new(derivative.From, eventType), everyEventMappers.ClaimFor(eventType.Id));
            }
        }

        SetupJoinSubscriptions(
            level,
            context,
            everyEventMappers,
            projectionDefinition.From.Keys.Select(_ => _.Id)
                .Concat(projectionDefinition.FromDerivatives?.SelectMany(_ => _.EventTypes.Select(type => type.Id)) ?? [])
                .ToHashSet());

        ChildEveryEventMappings.Subscribe(projection, projectionDefinition.FromEvery, propertyMappersForEveryEventType);

        LogUnmappedCollectionProperties(level, context);
    }

    void SetupFromEventProperty(ProjectionLevel level, SubscriptionContext context)
    {
        var projection = level.Projection;
        var fromEventProperty = level.Definition.FromEventProperty;
        if (fromEventProperty is null)
        {
            return;
        }

        var schemaProperty = context.RootReadModel.GetSchemaForLatestGeneration().GetSchemaPropertyForPropertyPath(level.AccessorPath);
        schemaProperty ??= new JsonSchemaProperty
        {
            Type = projection.TargetReadModelSchema.Type,
            Format = projection.TargetReadModelSchema.Format
        };

        var valueProvider = eventValueProviderExpressionResolvers.Resolve(schemaProperty, fromEventProperty.PropertyExpression);
        projection.Subscriptions.Add(
            projection.Event
                .WhereEventTypeEquals(fromEventProperty.Event, projection.GenerationDelivery)
                .AddChildFromEventProperty(level.AccessorPath, valueProvider, ChildrenOrderingFor(level)).Subscribe());
    }

    void SetupFromWithJoins(ProjectionLevel level, SubscriptionContext context, FromRegistration registration, IEnumerable<PropertyMapper<AppendedEvent, ExpandoObject>> propertyMappersForAllEventTypes)
    {
        var fromObservable = SetupFromDefinition(level, context, registration, propertyMappersForAllEventTypes);
        SetupJoinsForFromDefinition(level, context, new(registration, fromObservable));
    }

    /// <summary>
    /// A projection that subscribes to all events (the `all` block / .FromAll()) has no per-event-type `From`
    /// registration to hang its every-event mappers off - by design, since the entire point is to also cover
    /// event types that do not exist yet. Give it one subscription against every event instead, skipping event
    /// types already mapped by root `from`, derivative or join registrations so those do not get the
    /// every-event mappers applied again. Removal registrations do not carry every-event mappers.
    /// A join-only event whose join matches no read model receives no all-event fallback under its own
    /// event source id, unless the from-every definition opts in with UnmatchedJoinFallback; see
    /// the join subscription setup.
    /// </summary>
    /// <param name="level">The <see cref="ProjectionLevel"/> being set up.</param>
    /// <param name="propertyMappersForEveryEventType">The mappers applied to every event.</param>
    void SetupAllEventsSubscription(ProjectionLevel level, IReadOnlyList<PropertyMapper<AppendedEvent, ExpandoObject>> propertyMappersForEveryEventType)
    {
        var projection = level.Projection;
        var projectionDefinition = level.Definition;
        if (!projectionDefinition.SubscribesToAllEvents || level.IsChild)
        {
            return;
        }

        var mappedEventTypeIds = projectionDefinition.From.Keys
            .Concat(projectionDefinition.Join.Keys)
            .Concat(projectionDefinition.FromDerivatives?.SelectMany(_ => _.EventTypes) ?? [])
            .Concat(ChildEveryEventMappings.GetIncludedChildEventTypes(projection, projectionDefinition.FromEvery))
            .Select(_ => _.Id)
            .ToHashSet();
        projection.Event
            .Where(_ => !mappedEventTypeIds.Contains(_.Event.Context.EventType.Id))
            .Project(
                level.AccessorPath,
                level.IdentifiedBy,
                propertyMappersForEveryEventType,
                level.AccessorPath.IsRoot ? null : projection.InitialModelState,
                subscriptions: projection.Subscriptions,
                ordering: ChildrenOrderingFor(level));
    }

    void LogUnmappedCollectionProperties(ProjectionLevel level, SubscriptionContext context)
    {
        var projection = level.Projection;
        foreach (var unmapped in FindUnmappedCollectionProperties(level.Definition, level.Schema, projection.AutoMap, projection.NoAutoMapProperties, context.EventTypeSchemas))
        {
            var propertyPath = level.AccessorPath.IsRoot ? unmapped.Property : $"{level.AccessorPath.Path}.{unmapped.Property}";
            logger.CollectionPropertyAutoMapsToNothing(context.RootReadModel.DisplayName.ToString(), propertyPath, unmapped.EventTypes);
        }
    }

    void SetupJoinSubscriptions(
        ProjectionLevel level,
        SubscriptionContext context,
        EveryEventMappers everyEventMappers,
        HashSet<EventTypeId> keyedFromEventTypeIds)
    {
        var projection = level.Projection;
        var autoMap = level.AutoMapSettings;
        foreach (var (eventType, joinDefinition) in level.Definition.Join)
        {
            var mergedJoinProperties = GetMergedJoinProperties(joinDefinition, level.Schema, context.EventTypeSchemas.SchemaFor(eventType, projection.GenerationDelivery)?.Schema, autoMap.AutoMap, autoMap.NoAutoMapProperties);
            var propertyMappers = mergedJoinProperties.ConvertAll(kvp => ResolvePropertyMapper(projection, level.AccessorPath + kvp.Key, kvp.Value, eventType, context.EventTypeSchemas.SchemaFor(eventType, projection.GenerationDelivery)?.Schema));
            var claimedEveryEventMappers = everyEventMappers.ClaimFor(eventType.Id);
            propertyMappers.AddRange(claimedEveryEventMappers);
            var events = projection.Event.WhereEventTypeEquals(eventType, projection.GenerationDelivery);
            if (HasUnmatchedJoinFallback(level, keyedFromEventTypeIds, eventType))
            {
                // An unmatched root join applies only the every-event mappers, as an ordinary keyed write under the
                // from-every key. Everything else stays on the join path, so the event is never applied twice.
                events.Where(_ => _.JoinMatch == JoinMatch.UnmatchedWithFallback)
                    .Project(level.AccessorPath, level.IdentifiedBy, claimedEveryEventMappers, subscriptions: projection.Subscriptions);
                events = events.Where(_ => _.JoinMatch != JoinMatch.UnmatchedWithFallback);
            }

            var joinObservable = events
                .Join(level.AccessorPath + joinDefinition.On, !level.IsNested && keyedFromEventTypeIds.Contains(eventType.Id));

            ProjectJoined(level, joinObservable, propertyMappers);
        }
    }

    IObservable<ProjectionEventContext> SetupFromDefinition(
        ProjectionLevel level,
        SubscriptionContext context,
        FromRegistration registration,
        IEnumerable<PropertyMapper<AppendedEvent, ExpandoObject>> propertyMappersForAllEventTypes)
    {
        var projection = level.Projection;
        var schemaList = context.EventTypeSchemas.ToList();
        var matchingSchema = schemaList.SchemaFor(registration.EventType, projection.GenerationDelivery);
        var mergedFromProperties = GetMergedFromProperties(registration.Definition, level.Schema, matchingSchema?.Schema, projection.AutoMap, projection.NoAutoMapProperties);
        var propertyMappers = mergedFromProperties.ConvertAll(kvp => ResolvePropertyMapper(projection, level.AccessorPath + kvp.Key, kvp.Value, registration.EventType, matchingSchema?.Schema));
        propertyMappers.AddRange(propertyMappersForAllEventTypes);
        return projection.Event
            .WhereEventTypeEquals(registration.EventType, projection.GenerationDelivery)
            .Project(
                level.AccessorPath,
                level.IdentifiedBy,
                propertyMappers,
                level.AccessorPath.IsRoot ? null : projection.InitialModelState,
                subscriptions: projection.Subscriptions,
                ordering: ChildrenOrderingFor(level));
    }

    void SetupJoinsForFromDefinition(ProjectionLevel level, SubscriptionContext context, FromSubscription from)
    {
        // Notes: The purpose of this method is to hook up on every From definition that matches the eventType of the Join definition
        // and the join definition matching the property its joining on to then add actions for resolving a join post a projection of
        // the "from".
        foreach (var join in FindJoinExpressions(level, context, from.Registration))
        {
            SetupResolvedJoin(level, context, from.Observable, join);
        }
    }

    void SetupResolvedJoin(ProjectionLevel level, SubscriptionContext context, IObservable<ProjectionEventContext> fromObservable, KeyValuePair<EventType, JoinDefinition> join)
    {
        var (joinEventType, joinDefinition) = join;
        var autoMap = level.AutoMapSettings;
        var joinEventSchema = context.EventTypeSchemas.SchemaFor(joinEventType, level.Projection.GenerationDelivery)?.Schema;
        var mergedJoinProperties = GetMergedJoinProperties(joinDefinition, level.Schema, joinEventSchema, autoMap.AutoMap, autoMap.NoAutoMapProperties);
        var joinPropertyMappers = mergedJoinProperties.Select(kvp => ResolvePropertyMapper(level.Projection, level.AccessorPath + kvp.Key, kvp.Value, joinEventType, joinEventSchema)).ToArray();
        Task<AppendedEvent> ReleaseEvent(AppendedEvent storedEvent) => level.Projection.GenerationDelivery == EventGenerationDelivery.Pinned
            ? level.Projection.ReleaseEvent(joinEventType, storedEvent)
            : ReleaseCompatibilityJoinEvent(context, storedEvent);
        var resolvedJoin = fromObservable.ResolveJoin(
            context.EventSequenceStorage,
            joinEventType,
            level.AccessorPath + joinDefinition.On,
            logger,
            releasePinnedEvent: ReleaseEvent,
            forProjection: level.Projection.DateTimes.ForProjection);
        ProjectJoined(level, resolvedJoin, joinPropertyMappers);
    }

    async Task<AppendedEvent> ReleaseCompatibilityJoinEvent(SubscriptionContext context, AppendedEvent storedEvent)
    {
        var eventStore = context.Plan.EventStore;
        var eventTypes = context.EventTypesStorage ?? storage.GetEventStore(eventStore).EventTypes;
        var schemas = new Dictionary<EventType, EventTypeSchema>();
        await eventTypes.EnsureSchemasFor(schemas, [storedEvent]);
        if (StoredFutureReleaseScope.IsActive && (!schemas.ContainsKey(storedEvent.Context.EventType) || eventCompliance is null))
        {
            throw new InvalidOperationException("The projection future event cannot be released.");
        }

        if (eventCompliance is not null && (StoredFutureReleaseScope.IsActive || storedEvent.Context.Subject?.IsSet == true))
        {
            return await ProjectionEventContextExtensions.ReleaseJoinEventWithHistory(storedEvent, eventCompliance, schemas);
        }

        // Without a subject there is no release. The default filler skips protected fields in every payload.
        foreach (var (type, schema) in schemas)
        {
            var effective = await _schemaCache.GetProtectionSchemaFor(eventStore, type.Id, type.Generation, schema.Schema);
            schemas[type] = schema with { Schema = effective };
        }

        var filled = schemas.TryGetValue(storedEvent.Context.EventType, out var current)
            ? _contentDefaults.Fill(storedEvent, current.Schema)
            : storedEvent;
        return _contentDefaults.FillJoinHistory(filled, schemas);
    }

    PropertyMapper<AppendedEvent, ExpandoObject> ResolveEveryEventPropertyMapper(Projection projection, PropertyPath propertyPath, string expression) =>
        EveryEventPropertyMappers.WhenSourceIsPresent(propertyPath, expression, ResolvePropertyMapper(projection, propertyPath, expression));

    PropertyMapper<AppendedEvent, ExpandoObject> ResolvePropertyMapper(Projection projection, PropertyPath propertyPath, string expression, EventType? eventType = default, JsonSchema? eventSchema = default)
    {
        ValidateEventContentKey(propertyPath, eventType, eventSchema);
        var valueExpression = MappingValueExpression(expression);
        if (TemplateExpression.IsTemplate(valueExpression))
        {
            TemplateExpression.ValidateParts(valueExpression, eventSchema, _templateTypeFormats);
        }

        // Check if this is a dynamic property path (dictionary with runtime-determined keys)
        // Pattern: propertyName.$eventContext... or propertyName.$causedBy...
        var propertyPathString = propertyPath.Path;
        var isDynamicPropertyPath = propertyPathString.Contains(".$", StringComparison.Ordinal);

        // The path's own last segment (e.g. "id" in "eventCountByType.$eventContext.eventType.id") is part of
        // the dynamic key expression, not a real property on the read model - looking it up by that name would
        // risk matching an unrelated, identically-named top-level property and inheriting its schema (and
        // therefore its value type). Count/increment/decrement/add/subtract always work on int64; a plain set or
        // set once follows the value type the dictionary declares (additionalProperties), and without one keeps
        // the event value as is rather than forcing it into a number. A concrete base property is still
        // validated below.
        var schemaProperty = isDynamicPropertyPath
            ? ResolveDynamicValueSchemaProperty(projection, propertyPathString, expression)
            : ResolveStaticSchemaProperty(projection, propertyPath);

        if (isDynamicPropertyPath)
        {
            MarkBasePropertyAsDynamic(projection, propertyPath, propertyPathString);
        }

        var identityPath = projection.ChildrenPropertyPath + projection.IdentifiedByProperty;
        var isIdentity = projection.IdentifiedByProperty.IsSet &&
            (propertyPath == identityPath || propertyPathString.StartsWith(identityPath.Path + ".", StringComparison.Ordinal));
        return ResolvedCollectionPath.Mapper(
            projection,
            propertyPath,
            path => isIdentity && propertyMapperExpressionResolvers is ReadModelPropertyExpressionResolvers typed
                ? typed.Resolve(path, schemaProperty, expression, isIdentity: true)
                : propertyMapperExpressionResolvers.Resolve(path, schemaProperty, expression));
    }

    void ResolveEventsForProjection(Projection projection, IProjection[] childProjections, ProjectionDefinition projectionDefinition, PropertyPath actualIdentifiedByProperty, bool hasParent)
    {
        logger.ResolveEventsForProjectionStart(projection.Path, projectionDefinition.From.Count, childProjections.Length);

        // Sets up the key resolver used for root resolution - meaning what identifies the object / document we're working on / projecting to.
        var fromEventTypes = projectionDefinition.From
            .Where(_ => _.Key != projectionDefinition.FromEventProperty?.Event)
            .Select(kvp => GetEventTypeWithKeyResolver(projection, kvp.Key, kvp.Value.Key, actualIdentifiedByProperty, hasParent, kvp.Value.ParentKey)).ToArray();
        var keyedFromEventTypeIds = projectionDefinition.From.Keys.Select(_ => _.Id)
            .Concat(projectionDefinition.FromDerivatives?.SelectMany(_ => _.EventTypes.Select(type => type.Id)) ?? [])
            .ToHashSet();
        var fallbackEnabled = !hasParent && projectionDefinition.SubscribesToAllEvents && projectionDefinition.FromEvery.UnmatchedJoinFallback;
        var joinEventTypes = projectionDefinition.Join.Select(kvp => GetEventTypeWithKeyResolverForJoin(
            projection,
            kvp.Key,
            kvp.Value.Key,
            actualIdentifiedByProperty,
            kvp.Value.On,
            fallbackEnabled && !keyedFromEventTypeIds.Contains(kvp.Key.Id) ? projectionDefinition.FromEvery.Key : null)).ToArray();
        var removedWithEventTypes = projectionDefinition.RemovedWith.Select(kvp => GetEventTypeWithKeyResolver(projection, kvp.Key, kvp.Value.Key, actualIdentifiedByProperty, hasParent, kvp.Value.ParentKey)).ToArray();
        var removedWithJoinEventTypes = hasParent
            ? projectionDefinition.RemovedWithJoin.Select(kvp => GetEventTypeWithKeyResolverForJoin(projection, kvp.Key, kvp.Value.Key, actualIdentifiedByProperty, actualIdentifiedByProperty)).ToArray()
            : [];

        // Collect event types from all nested definitions (nested objects use the same key resolver as the parent)
        var nestedEventTypes = CollectNestedEventTypes(projection, projectionDefinition.Nested, actualIdentifiedByProperty, hasParent, projection.ChildrenPropertyPath);

        // Combine all operation-type contributions per event type. The same event type can be registered
        // through multiple mechanisms simultaneously — e.g. class-level [FromEvent<T>] on the parent +
        // a nested definition that also projects T via [SetFrom<T>] on its properties. We OR the
        // ProjectionOperationType flags together so a single event type can carry multiple operation
        // semantics (From + Remove, From + Join, etc.) without colliding on dictionary insert.
        // Derivative and from-event-property registrations count too: a parent derives ChildrenAffected from its
        // children's entries, so an event type a child handles only that way must be in the child's map or the
        // parent would treat the event as one that creates its own instance.
        var operationTypes = fromEventTypes.Select(_ => (_.EventType, Op: projectionDefinition.From[_.EventType].UpdateOnly
                ? ProjectionOperationType.From | ProjectionOperationType.UpdateOnly
                : ProjectionOperationType.From))
            .Concat(joinEventTypes.Select(_ => (_.EventType, Op: ProjectionOperationType.Join)))
            .Concat(removedWithEventTypes.Select(_ => (_.EventType, Op: ProjectionOperationType.Remove)))
            .Concat(removedWithJoinEventTypes.Select(_ => (_.EventType, Op: ProjectionOperationType.Join | ProjectionOperationType.Remove)))
            .Concat(nestedEventTypes.Select(_ => (_.Event.EventType, Op: _.Operation)))
            .Concat(GetDerivativeAndEventPropertyOperations(projectionDefinition))
            .GroupBy(t => t.EventType)
            .ToDictionary(g => g.Key, g => g.Aggregate(ProjectionOperationType.None, (acc, x) => acc | x.Op));

        List<EventTypeWithKeyResolver> eventsForProjection = [.. fromEventTypes, .. joinEventTypes, .. removedWithEventTypes, .. removedWithJoinEventTypes, .. nestedEventTypes.Select(_ => _.Event)];
        foreach (var fromDerivativeDefinition in projectionDefinition.FromDerivatives ?? [])
        {
            eventsForProjection.AddRange(fromDerivativeDefinition.EventTypes.Select(eventType => GetEventTypeWithKeyResolver(projection, eventType, fromDerivativeDefinition.From.Key, actualIdentifiedByProperty, hasParent, fromDerivativeDefinition.From.ParentKey)));
        }

        if (projectionDefinition.FromEventProperty is not null)
        {
            eventsForProjection.Add(new EventTypeWithKeyResolver(projectionDefinition.FromEventProperty.Event, keyResolvers.FromEventSourceId, ResolvesToEventSourceId: true));
        }

        var distinctOwnEventTypes = eventsForProjection.DistinctBy(_ => _.EventType).Select(_ => _.EventType).ToArray();

        foreach (var child in childProjections)
        {
            var childTypes = child.EventTypesWithKeyResolver.Where(_ => !eventsForProjection.Exists(e => e.EventType == _.EventType));
            logger.CollectingEventsFromChild(childTypes.Count(), child.Path);
            eventsForProjection.AddRange(childTypes);
        }

        // TODO: This has an implication in that only one key resolver can exist for each event type, meaning that an event type
        // can only be used once for a projection, including child projections.
        var distinctEventTypes = eventsForProjection.DistinctBy(_ => _.EventType).ToArray();
        logger.ResolveEventsForProjectionComplete(distinctEventTypes.Length, projection.Path);

        // An event reached only by subscribing to every event type has no FromDefinition to carry a key, so the
        // one declared for the from-every clause is resolved here - where the projection it belongs to exists.
        // Defaulting to the event source id keeps every definition written before a key could be declared keying
        // exactly as it did.
        if (projectionDefinition.SubscribesToAllEvents)
        {
            SetAllEventsKeyResolver(projection, projectionDefinition, actualIdentifiedByProperty);
        }

        projection.SetEventTypesWithKeyResolvers(
            distinctEventTypes,
            distinctOwnEventTypes,
            operationTypes);
        projection.SupportsExactlyOnceJoinWrites = !hasParent &&
            ExactlyOnceJoinClassification.IsEligible(projectionDefinition, distinctEventTypes, operationTypes);
    }

    void SetAllEventsKeyResolver(Projection projection, ProjectionDefinition projectionDefinition, PropertyPath actualIdentifiedByProperty)
    {
        var allEventsKey = projectionDefinition.FromEvery.Key;

        // The default key is the event source id expression, which has a resolver of its own and so comes back
        // from GetKeyResolverFor reporting that it did not resolve to the event source id. It plainly does, and
        // saying otherwise costs every existing from-every projection its fine-grained locking.
        var resolvesToEventSourceId =
            allEventsKey is null ||
            allEventsKey.Value.Length == 0 ||
            allEventsKey.Value == WellKnownExpressions.EventSourceId;

        var keyResolver = GetKeyResolverFor(projection, allEventsKey, actualIdentifiedByProperty).Resolver;
        if (!resolvesToEventSourceId)
        {
            // Every key expression reads only the event, so page preparation can keep planning with the wrapped resolver.
            keyResolver = PageKeyResolver.Pure(new EveryEventKeyResolver(keyResolver, projection, logger).Resolve);
        }

        projection.SetAllEventsKeyResolver(keyResolver, resolvesToEventSourceId);
    }

    List<(EventTypeWithKeyResolver Event, ProjectionOperationType Operation)> CollectNestedEventTypes(
        Projection projection,
        IReadOnlyDictionary<PropertyPath, ChildrenDefinition>? nested,
        PropertyPath actualIdentifiedByProperty,
        bool hasParent,
        PropertyPath parentPath)
    {
        if (nested is null || nested.Count == 0)
        {
            return [];
        }

        var result = new List<(EventTypeWithKeyResolver Event, ProjectionOperationType Operation)>();

        foreach (var kvp in nested)
        {
            var nestedDefinition = kvp.Value;
            var nestedPath = parentPath.IsRoot ? kvp.Key : parentPath + kvp.Key;

            // Nested objects live in the parent document, but joins still resolve against their full property path.
            result.AddRange(nestedDefinition.From.Select(f => (
                GetEventTypeWithKeyResolver(projection, f.Key, f.Value.Key, actualIdentifiedByProperty, hasParent, f.Value.ParentKey),
                ProjectionOperationType.From)));

            result.AddRange(nestedDefinition.Join.Select(j => (
                hasParent
                    ? GetEventTypeWithKeyResolverForNestedJoinBeneathChildren(projection, j.Key, j.Value.Key, nestedPath + j.Value.On)
                    : GetEventTypeWithKeyResolverForJoin(projection, j.Key, j.Value.Key, actualIdentifiedByProperty, nestedPath + j.Value.On),
                ProjectionOperationType.Join)));

            result.AddRange(nestedDefinition.RemovedWith.Select(r => (
                GetEventTypeWithKeyResolver(projection, r.Key, r.Value.Key, actualIdentifiedByProperty, hasParent, r.Value.ParentKey),
                ProjectionOperationType.Remove)));

            result.AddRange(CollectNestedEventTypes(projection, nestedDefinition.Nested, actualIdentifiedByProperty, hasParent, nestedPath));
        }

        return result;
    }

    EventTypeWithKeyResolver GetEventTypeWithKeyResolverForJoin(Projection projection, EventType eventType, PropertyExpression key, PropertyPath actualIdentifiedByProperty, PropertyPath joinOnProperty, PropertyExpression? unmatchedJoinFallbackKey = null)
    {
        // A ROOT join resolves against its join-ON type, not the read model's key type: the join-ON value can be a
        // string while the root key is a Guid. Only explicit temporal join values need checking here.
        // ForJoin matches it against existing roots, leaving row-creation-time ResolveJoin backfill unchanged.
        // A CHILD join keeps the key-expression resolver: its resolved value becomes the child's array-indexer
        // identifier, which must be typed to the child's identified-by property to locate the child.
        var keyResolver = projection.HasParent
            ? GetKeyResolverFor(projection, key, actualIdentifiedByProperty).Resolver
            : GetRootJoinKeyResolver(key, projection.TargetReadModelSchema.GetTargetTypeForPropertyPath(joinOnProperty, _typeFormats));
        keyResolver = keyResolvers.ForJoin(projection, keyResolver, actualIdentifiedByProperty, joinOnProperty);
        if (unmatchedJoinFallbackKey is not null)
        {
            var everyEventKeyResolver = new EveryEventKeyResolver(GetKeyResolverFor(projection, unmatchedJoinFallbackKey, actualIdentifiedByProperty).Resolver, projection, logger);
            keyResolver = WithUnmatchedJoinFallback(keyResolver, everyEventKeyResolver.Resolve, joinOnProperty);
        }

        // A join matches the event against existing roots by a joined value, collapsing distinct event sources onto
        // one document, so it is never purely event-source-keyed.
        return new EventTypeWithKeyResolver(eventType, keyResolver);
    }

    EventTypeWithKeyResolver GetEventTypeWithKeyResolverForNestedJoinBeneathChildren(Projection projection, EventType eventType, PropertyExpression key, PropertyPath joinOnProperty)
    {
        // The join key is compared with the nested on-property of each child, not with the child's identifier, so it
        // checks against the type of the on-property, as a root join does. The child's array indexer carries the on-property
        // relative to the child, which SaveChanges uses to find every child holding the join key.
        var onPropertyInChild = PropertyPath.CreateFrom([.. joinOnProperty.Segments.Skip(projection.ChildrenPropertyPath.Segments.Count())]);
        var keyResolver = keyResolvers.ForJoin(projection, GetRootJoinKeyResolver(key, projection.TargetReadModelSchema.GetTargetTypeForPropertyPath(joinOnProperty, _typeFormats)), onPropertyInChild, joinOnProperty);
        return new EventTypeWithKeyResolver(eventType, keyResolver);
    }

    KeyResolver GetRootJoinKeyResolver(PropertyExpression key, Type? targetType)
    {
        // A missing property falls back to the event source id, as a root join did before it honored its key.
        var keyProvider = GetRootJoinKeyValueProvider(key);
        if (KeyValueProviders.IsTemporalKeyType(targetType) && keyProvider is not null)
        {
            var provider = keyProvider;
            keyProvider = @event => KeyValueProviders.CheckTemporalKey(targetType, provider(@event), key.Value)!;
        }

        return keyProvider is null
            ? keyResolvers.FromEventSourceId
            : keyResolvers.FromEventValueProviderWithFallbackToEventSourceId(keyProvider);
    }

    ValueProvider<AppendedEvent>? GetRootJoinKeyValueProvider(PropertyExpression key) =>
        CanResolveKey(key) && new EventContentExpressionResolver().CanResolve(key)
            ? new EventContentExpressionResolver().Resolve(key)
            : null;

    void WarnUnsupportedRootJoinKey(Projection projection, ProjectionDefinition definition)
    {
        if (FindUnsupportedRootJoinKey(definition) is { } key)
        {
            logger.UnsupportedRootJoinKey(projection.Identifier.Value, key.Value);
        }

        static PropertyExpression? FindUnsupportedRootJoinKey(ProjectionDefinition definition)
        {
            var unsupportedKey = definition.Join.Values.Select(join => join.Key).FirstOrDefault(key =>
                !string.IsNullOrEmpty(key.Value) && key != WellKnownExpressions.EventSourceId &&
                !new EventContentExpressionResolver().CanResolve(key));
            return unsupportedKey ?? definition.Nested?.Values.Select(FindUnsupportedRootJoinKey).FirstOrDefault(key => key is not null);
        }
    }

    EventTypeWithKeyResolver GetEventTypeWithKeyResolver(Projection projection, EventType eventType, PropertyExpression key, PropertyPath actualIdentifiedByProperty, bool hasParent, PropertyExpression? parentKey)
    {
        logger.GetEventTypeWithKeyResolverStart(
            eventType.Id.ToString(),
            hasParent,
            parentKey?.Value,
            projection.HasParent,
            projection.HasParent ? projection.Parent!.IdentifiedByProperty.Path : "N/A");

        var (keyResolver, resolvesToEventSourceId) = GetKeyResolverFor(projection, key, actualIdentifiedByProperty);
        if (!hasParent)
        {
            return new EventTypeWithKeyResolver(eventType, keyResolver, resolvesToEventSourceId);
        }

        // Default to EventSourceId for parent key when not explicitly specified
        // This supports the parent-keyed pattern where the EventSourceId represents the parent's identifier
        var effectiveParentKey = parentKey;
        if (effectiveParentKey is null || string.IsNullOrEmpty(effectiveParentKey.Value))
        {
            effectiveParentKey = new PropertyExpression(WellKnownExpressions.EventSourceId);
            logger.GetEventTypeWithKeyResolverInferredParentKey(effectiveParentKey.Value, true);
        }

        var parentProjection = projection.HasParent ? projection.Parent! : projection;
        var parentIdentifiedByProperty = projection.HasParent ? projection.Parent!.IdentifiedByProperty : actualIdentifiedByProperty;
        var parentKeyResolver = GetParentKeyResolverFor(parentProjection, effectiveParentKey, parentIdentifiedByProperty);
        keyResolver = keyResolvers.FromParentHierarchy(projection, keyResolver, parentKeyResolver, actualIdentifiedByProperty, IsConstantExpression(effectiveParentKey));

        // A parent-hierarchy resolver routes the child event to its parent document, collapsing distinct event
        // sources onto one document, so it is never purely event-source-keyed.
        return new EventTypeWithKeyResolver(eventType, keyResolver);
    }

    (KeyResolver Resolver, bool ResolvesToEventSourceId) GetKeyResolverFor(IProjection projection, PropertyExpression? key, PropertyPath actualIdentifiedByProperty)
    {
        if (CanResolveKey(key))
        {
            return (keyExpressionResolvers.Resolve(projection, key, actualIdentifiedByProperty),
                key.Value == WellKnownExpressions.EventSourceId && KeyConversionPreservesIdentity(projection, actualIdentifiedByProperty));
        }

        return (keyResolvers.FromEventSourceId, true);
    }

    KeyResolver GetParentKeyResolverFor(IProjection projection, PropertyExpression? key, PropertyPath actualIdentifiedByProperty)
    {
        logger.GetParentKeyResolverFor(key?.Value, false);

        if (CanResolveKey(key))
        {
            return keyExpressionResolvers.Resolve(projection, key, actualIdentifiedByProperty);
        }

        return keyResolvers.FromEventSourceId;
    }

    bool CanResolveKey([NotNullWhen(true)] PropertyExpression? key) =>
        key is not null && key.Value.Length != 0 && keyExpressionResolvers.CanResolve(key);

    sealed record ProjectionTarget(ProjectionDefinition Definition, JsonSchema Schema, PropertyPath AccessorPath, PropertyPath IdentifiedBy);

    sealed class FingerprintEventDefinitionsConverter<TDefinition> : ReadOnlyDictionaryJsonConverter<EventType, TDefinition>
    {
        protected override EventType GetKeyFromString(string key) => EventType.Parse(key);
        protected override string GetKeyString(EventType key) => key.ToString();
    }

    sealed record SubscriptionContext(
        ProjectionPlan Plan,
        IEventSequenceStorage EventSequenceStorage,
        IEventTypesStorage? EventTypesStorage,
        IEnumerable<EventTypeSchema> EventTypeSchemas,
        ReadModelDefinition RootReadModel);

    sealed record ProjectionLevel(
        Projection Projection,
        ProjectionTarget Target,
        bool IsChild,
        bool IsNested = false,
        AutoMapSettings? NestedAutoMap = null,
        ProjectionLevel? Owner = null)
    {
        public ProjectionDefinition Definition => Target.Definition;

        public JsonSchema Schema => Target.Schema;

        public PropertyPath AccessorPath => Target.AccessorPath;

        public PropertyPath IdentifiedBy => Target.IdentifiedBy;

        public AutoMapSettings AutoMapSettings => NestedAutoMap ?? new(Projection.AutoMap, Projection.NoAutoMapProperties);
    }

    sealed record FromRegistration(FromDefinition Definition, EventType EventType);

    sealed record FromSubscription(FromRegistration Registration, IObservable<ProjectionEventContext> Observable);

    sealed class EveryEventMappers(List<PropertyMapper<AppendedEvent, ExpandoObject>> mappers)
    {
        readonly HashSet<EventTypeId> _mappedEventTypeIds = [];

        public List<PropertyMapper<AppendedEvent, ExpandoObject>> ClaimFor(EventTypeId eventTypeId) =>
            _mappedEventTypeIds.Add(eventTypeId) ? mappers : [];
    }
}
