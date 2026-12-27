// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Reactive.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Clients;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Contracts.Primitives;
using Cratis.Chronicle.Contracts.Projections;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Projections;
using Cratis.Chronicle.Projections.Engine.DeclarationLanguage;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Registrations;
using Cratis.Chronicle.Registrations.Telemetry;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Security;
using Cratis.Chronicle.Services.Events;
using Cratis.Chronicle.Services.Projections.Definitions;
using Cratis.Chronicle.Services.ReadModels;
using Cratis.Chronicle.Setup;
using Cratis.Chronicle.Storage;
using Grpc.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ProtoBuf.Grpc;
using ContractProjectionDefinitionParsingErrors = Cratis.Chronicle.Contracts.Projections.ProjectionDeclarationParsingErrors;
using ContractProjectionPreview = Cratis.Chronicle.Contracts.Projections.ProjectionPreview;
using RegistrationIntentState = Cratis.Chronicle.Storage.Registrations.RegistrationIntentState;
using WellKnownSinkTypes = Cratis.Chronicle.Concepts.Sinks.WellKnownSinkTypes;

namespace Cratis.Chronicle.Services.Projections;

/// <summary>
/// Represents an implementation of <see cref="IProjections"/>.
/// </summary>
/// <param name="grainFactory"><see cref="IGrainFactory"/> for creating grains.</param>
/// <param name="expandoObjectConverter"><see cref="IExpandoObjectConverter"/> for converting ExpandoObjects.</param>
/// <param name="jsonSerializerOptions">The <see cref="JsonSerializerOptions"/>.</param>
/// <param name="languageService"><see cref="ILanguageService"/> for handling projection declaration language.</param>
/// <param name="serviceProvider"><see cref="IServiceProvider"/> for accessing services.</param>
/// <param name="readModelsCompliance"><see cref="IReadModelsCompliance"/> for decrypting PII fields in previewed read model instances.</param>
/// <param name="localSiloDetails">The local silo details for locating client connections.</param>
/// <param name="connectionOwnership"><see cref="IConnectionOwnership"/> telling which caller opened each connection.</param>
/// <param name="options">The <see cref="IOptions{ChronicleOptions}"/> for configuration.</param>
/// <param name="logger">The logger.</param>
/// <param name="namespaceCasing">The namespace casing resolver.</param>
/// <param name="telemetry">The optional registration metrics recorder.</param>
/// <param name="reservationVerifier">The silo-wide verifier for pending reservation checks.</param>
internal sealed class Projections(
    IGrainFactory grainFactory,
    IExpandoObjectConverter expandoObjectConverter,
    JsonSerializerOptions jsonSerializerOptions,
    ILanguageService languageService,
    IServiceProvider serviceProvider,
    IReadModelsCompliance readModelsCompliance,
    ILocalSiloDetails localSiloDetails,
    IConnectionOwnership connectionOwnership,
    IOptions<ChronicleOptions> options,
    ILogger<Projections> logger,
    INamespaceCasing namespaceCasing,
    IRegistrationTelemetry? telemetry = null,
    IConnectionReservationVerifier? reservationVerifier = null) : IProjections
{
    /// <summary>
    /// The property a materialized read model carries its key in, which is what the read side looks it up by.
    /// </summary>
    const string ReadModelKeyProperty = "_id";

    /// <summary>
    /// The property names a projection may have tagged a read model's key with, in the order it
    /// resolves them from the read model's schema.
    /// </summary>
    static readonly string[] _projectedKeyPropertyNames = [ReadModelKeyProperty, "Id", "id"];

    /// <inheritdoc/>
    public async Task Register(RegisterRequest request, CallContext context = default)
    {
        using var duration = RegistrationTelemetry.StartDuration(telemetry, RegistrationKind.Projections);
        telemetry?.Received(RegistrationKind.Projections, request.Projections.Count);
        await EnsureRegistrationAllowed(request, context);

        var projectionsManager = grainFactory.GetGrain<IProjectionsManager>(request.EventStore);
        var owner = (Concepts.Projections.ProjectionOwner)(int)request.Owner;
        var projections = request.Projections.Select(_ => _.ToChronicle(owner)).ToArray();
        EnsurePublicSequences(projections);

        if (!string.IsNullOrEmpty(request.ConnectionId))
        {
            var access = await connectionOwnership.Verify(grainFactory, reservationVerifier, request.ConnectionId, ConnectionCallers.From(context, options.Value).Owner, options.Value.Clustering.ResponseTimeout, cancellationToken: context.CancellationToken);
            if (access == ConnectionAccessOutcome.Unverifiable)
            {
                logger.ConnectionOwnershipUnverifiable(request.EventStore, request.ConnectionId);
            }
            else if (access == ConnectionAccessOutcome.Denied)
            {
                logger.DeclarationsSkippedForConnection(request.EventStore, request.ConnectionId);
            }
            else
            {
                try
                {
                    // Connection lookup must not occupy the non-reentrant manager's registration turn.
                    await ProjectionDeclarations.Record(grainFactory, localSiloDetails.SiloAddress, new(request.ConnectionId), request.EventStore, projections.Select(projection => projection.Identifier), request.Version);
                }
                catch (Exception exception)
                {
                    logger.FailedRecordingDeclarations(exception, request.EventStore, request.ConnectionId);
                }
            }
        }

        try
        {
            // A full set can only be attributed to an application when the client identified itself. Without that,
            // several applications sharing the event store would each retire the others' projections.
            var registrant = string.IsNullOrEmpty(request.Registrant) ? null : request.Registrant;
            var version = string.IsNullOrWhiteSpace(request.Version) ? null : request.Version;
            Concepts.Projections.ProjectionOwner? fullSetOwner = request.FullSet && registrant is not null ? owner : null;
            var submission = new ProjectionRegistrationSubmission(projections, fullSetOwner, registrant, version);
            if (!TryComputeSignature(submission, out var signature))
            {
                using var directRoute = RegistrationRoute.Enter(RegistrationRoute.Origin.Client, RegistrationKind.Projections);
                await projectionsManager.Register(projections, fullSetOwner, registrant, version);
                return;
            }

            // The kernel takes the registration in and answers; applying it happens in the background, so what the
            // kernel is busy with does not reach the client. A silo that cannot take the registration in leaves it to be applied first.
            if (await TryAdmit(request.EventStore, signature, submission))
            {
                return;
            }

            // A caller that gives up cancels the registration it was waiting for, so that it does not keep running for nobody.
            using var cancellation = new GrainCancellationTokenSource();
            await using var abandonment = context.CancellationToken.Register(() => _ = cancellation.Cancel());
            using (RegistrationRoute.Enter(RegistrationRoute.Origin.Client, RegistrationKind.Projections))
            {
                await SharedProjectionRegistration.Register(projectionsManager, signature, projections, fullSetOwner, registrant, version, cancellation.Token);
            }
        }
        catch (RegistrationBusyException busy)
        {
            // A retryable answer in place of a call timeout; the caller retries after the interval.
            throw RetryLater.Create(busy.Message, busy.RetryAfter);
        }
        catch (Exception exception)
        {
            throw ProjectionRegistrationFailed.For(request.EventStore, projections.Select(_ => _.Identifier), exception);
        }
    }

    /// <inheritdoc/>
    public async Task<Contracts.Projections.RegistrationStatus> GetRegistrationStatus(GetRegistrationStatusRequest request, CallContext context = default)
    {
        await SystemStoreGuard.Ensure(context, new(request.EventStore), StoreAccess.Read);
        var status = await grainFactory.GetGrain<IRegistrationInbox>(request.EventStore).GetStatus(Storage.Registrations.RegistrationKind.Projections, request.Registrant);
        return new Contracts.Projections.RegistrationStatus
        {
            State = (Contracts.Projections.RegistrationState)(int)status.State,
            Revision = status.Revision,
            AppliedRevision = status.AppliedRevision,
            Failure = status.Failure
        };
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<ProjectionDefinition>> GetAllDefinitions(GetAllDefinitionsRequest request, CallContext context = default)
    {
        await SystemStoreGuard.Ensure(context, new(request.EventStore), StoreAccess.Read);
        var projectionsManager = grainFactory.GetGrain<IProjectionsManager>(request.EventStore);
        var definitions = await projectionsManager.GetProjectionDefinitions();
        return definitions.Select(p => p.ToContract()).ToArray();
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<Contracts.Projections.ProjectionWithDeclaration>> GetAllDeclarations(GetAllDeclarationsRequest request, CallContext context = default)
    {
        await SystemStoreGuard.Ensure(context, new(request.EventStore), StoreAccess.Read);
        var projectionsManager = grainFactory.GetGrain<IProjectionsManager>(request.EventStore);
        var definitions = await projectionsManager.GetProjectionDeclarations();
        return definitions.Select(p => new Contracts.Projections.ProjectionWithDeclaration
        {
            Identifier = p.Identifier,
            ContainerName = p.ContainerName.Value,
            Declaration = p.Declaration,
            DeclarationUnavailableReason = p.DeclarationUnavailableReason ?? string.Empty
        }).ToArray();
    }

    /// <inheritdoc/>
    public async Task<OneOf<ContractProjectionPreview, ContractProjectionDefinitionParsingErrors>> Preview(PreviewProjectionRequest request, CallContext context = default)
    {
        if (EventSequenceIdExtensions.IsSystemSequence(request.EventSequenceId)) throw SystemStoreGuard.RefusedException();
        await SystemStoreGuard.Ensure(context, new(request.EventStore, request.Namespace, request.EventSequenceId, request.DraftReadModel?.Identifier), StoreAccess.Read);
        request.Namespace = (await namespaceCasing.Canonicalize(request.EventStore, request.Namespace)).Value;
        if (languageService.IsGraphDeclaration(request.Declaration ?? string.Empty))
        {
            return new OneOf<ContractProjectionPreview, ContractProjectionDefinitionParsingErrors>(new ContractProjectionDefinitionParsingErrors
            {
                Errors = [new ProjectionDeclarationSyntaxError
                {
                    Line = 1,
                    Column = 1,
                    Message = "Previewing a graph projection is not supported; save it and read the graph from the graph database"
                }]
            });
        }

        var storage = serviceProvider.GetRequiredService<IStorage>();
        var eventSequenceStorage = storage
            .GetEventStore(request.EventStore)
            .GetNamespace(request.Namespace)
            .GetEventSequence(request.EventSequenceId);

        var allReadModels = await storage.GetEventStore(request.EventStore).ReadModels.GetAll();

        // If a draft read model is provided, create a temporary read model definition for preview
        ReadModelDefinition? draftDefinition = null;
        if (request.DraftReadModel is not null)
        {
            draftDefinition = CreateDraftReadModelDefinition(request.DraftReadModel);
            allReadModels = allReadModels
                .Where(_ => _.Identifier != draftDefinition.Identifier)
                .Append(draftDefinition)
                .ToList();
        }

        var eventTypeSchemas = await storage.GetEventStore(request.EventStore).EventTypes.GetLatestForAllEventTypes();

        var compileResult = languageService.Compile(
            request.Declaration ?? string.Empty,
            Concepts.Projections.ProjectionOwner.Server,
            allReadModels,
            eventTypeSchemas);

        return await compileResult.Match(
            async definition =>
            {
                EnsurePublicSequence(definition);
                await SystemStoreGuard.Ensure(context, new(request.EventStore, definition.Identifier, definition.ReadModel, definition.EventSequenceId), StoreAccess.Read, namespaceAddressed: false);
                definition = definition with { EventSequenceId = request.EventSequenceId };
                ReadModelDefinition? readModelDefinition;
                var isInferredReadModel = definition.ReadModel == ReadModelIdentifier.Inferred;

                if (isInferredReadModel)
                {
                    // Build an inferred read model definition from the event type schemas
                    readModelDefinition = CreateInferredReadModelDefinition(definition.Identifier.Value, definition.From.Keys, eventTypeSchemas);
                }
                else
                {
                    // Find the read model definition - need to handle potential empty schemas gracefully
                    readModelDefinition = allReadModels.FirstOrDefault(r => r.Identifier == definition.ReadModel);

                    if (readModelDefinition is null || readModelDefinition.Schemas.Count == 0)
                    {
                        return new OneOf<ContractProjectionPreview, ContractProjectionDefinitionParsingErrors>(
                            new ContractProjectionDefinitionParsingErrors
                            {
                                Errors = [new ProjectionDeclarationSyntaxError
                                {
                                    Line = 1,
                                    Column = 1,
                                    Message = $"Read model '{definition.ReadModel}' not found"
                                }]
                            });
                    }

                    definition = definition with { ReadModel = readModelDefinition.Identifier };
                }

                var projectionId = ProjectionId.CreatePreviewId();
                var projectionKey = new ProjectionKey(projectionId, request.EventStore);
                var projection = grainFactory.GetGrain<IProjection>(projectionKey);
                await projection.SetDefinition(definition);

                IEnumerable<EventType> eventTypes;
                if (definition.SubscribesToAllEvents)
                {
                    eventTypes = [];
                }
                else if (isInferredReadModel || (draftDefinition is not null && readModelDefinition.Identifier == draftDefinition.Identifier))
                {
                    eventTypes = await projection.GetEventTypesForPreview(readModelDefinition);
                }
                else
                {
                    eventTypes = await projection.GetEventTypes();
                }

                // Fetch a limited number of events and group them by correlation id
                const int defaultLimit = 1000;
                using var cursor = await eventSequenceStorage.GetEventsWithLimit(EventSequenceNumber.First, defaultLimit, eventTypes: eventTypes);
                var events = new List<AppendedEvent>();

                while (await cursor.MoveNext())
                {
                    events.AddRange(cursor.Current.Select(@event => PublicEventContentRedactor.Redact(@event, jsonSerializerOptions)));
                }

                IEnumerable<System.Dynamic.ExpandoObject> result;
                if (isInferredReadModel || (draftDefinition is not null && readModelDefinition.Identifier == draftDefinition.Identifier))
                {
                    result = await projection.ProcessForPreview(request.Namespace, events, readModelDefinition);
                }
                else
                {
                    result = await projection.Process(request.Namespace, events);
                }

                var schema = readModelDefinition.GetSchemaForLatestGeneration();
                var releasedResult = await ReleaseComplianceForPreview(request.EventStore, request.Namespace, schema, result);

                var readModels = releasedResult
                    .Select(r => WithReadModelKey(r, expandoObjectConverter.ToJsonObject(r, schema)).ToString())
                    .ToArray();

                return new OneOf<ContractProjectionPreview, ContractProjectionDefinitionParsingErrors>(new ContractProjectionPreview
                {
                    ReadModelEntries = readModels,
                    ReadModel = readModelDefinition.ToContract()
                });
            },
            errors => Task.FromResult(new OneOf<ContractProjectionPreview, ContractProjectionDefinitionParsingErrors>(errors.ToContract())));
    }

    /// <inheritdoc/>
    public async Task<SaveProjectionResult> Save(SaveProjectionRequest request, CallContext context = default)
    {
        await SystemStoreGuard.EnsureNotSystem(context, new(request.EventStore, request.Namespace, request.EventSequenceId, request.DraftReadModel?.Identifier), StoreAccess.Manage);
        request.Namespace = (await namespaceCasing.Canonicalize(request.EventStore, request.Namespace)).Value;
        var storage = serviceProvider.GetRequiredService<IStorage>();
        if (languageService.IsGraphDeclaration(request.Declaration ?? string.Empty))
        {
            return await SaveGraph(request, storage);
        }

        var allReadModels = await storage.GetEventStore(request.EventStore).ReadModels.GetAll();

        // If a draft read model is provided, include a temporary definition for compilation
        ReadModelDefinition? draftDefinition = null;
        if (request.DraftReadModel is not null)
        {
            draftDefinition = CreateDraftReadModelDefinition(request.DraftReadModel);
            allReadModels = allReadModels
                .Where(_ => _.Identifier != draftDefinition.Identifier)
                .Append(draftDefinition)
                .ToList();
        }

        var eventTypeSchemas = await storage.GetEventStore(request.EventStore).EventTypes.GetLatestForAllEventTypes();

        var compileResult = languageService.Compile(
            request.Declaration ?? string.Empty,
            Concepts.Projections.ProjectionOwner.Server,
            allReadModels,
            eventTypeSchemas,
            (Concepts.Observation.EventGenerationDelivery)request.GenerationDelivery);

        return await compileResult.Match(
            async definition =>
            {
                EnsurePublicSequence(definition);
                SystemStoreGuard.EnsureNotSystem(new(request.EventStore, definition.Identifier, definition.ReadModel, definition.EventSequenceId));
                var readModelDefinition = allReadModels.FirstOrDefault(r => r.Identifier == definition.ReadModel);

                // When the declaration has no explicit => ReadModel, the compiler returns ReadModelIdentifier.Inferred.
                // If the caller has provided a DraftReadModel (name for the new type), infer the schema from events
                // and build a full read model definition so that we can register both the type and the projection.
                if (definition.ReadModel == ReadModelIdentifier.Inferred)
                {
                    if (draftDefinition is null)
                    {
                        return new SaveProjectionResult
                        {
                            Errors = [new ProjectionDeclarationSyntaxError
                            {
                                Line = 1,
                                Column = 1,
                                Message = "Cannot save a projection without a read model type. Provide a read model name."
                            }]
                        };
                    }

                    var inferredSchema = InferSchema(definition.From.Keys, eventTypeSchemas, draftDefinition.DisplayName);
                    if (RefuseUncoveredInferredTargets(definition, inferredSchema, draftDefinition.DisplayName) is { } refused)
                    {
                        return refused;
                    }

                    var inferredSchemas = new Dictionary<ReadModelGeneration, JsonSchema>
                    {
                        { ReadModelGeneration.First, inferredSchema }
                    };

                    readModelDefinition = new ReadModelDefinition(
                        draftDefinition.Identifier,
                        draftDefinition.ContainerName,
                        draftDefinition.DisplayName,
                        ReadModelOwner.Server,
                        ReadModelSource.User,
                        ReadModelObserverType.Projection,
                        ReadModelObserverIdentifier.Unspecified,
                        new Concepts.Sinks.SinkDefinition(Concepts.Sinks.SinkConfigurationId.None, WellKnownSinkTypes.MongoDB),
                        inferredSchemas,
                        []);

                    // Point the draft registration at the same (inferred-schema) definition.
                    draftDefinition = readModelDefinition;

                    // Redirect the projection definition to the user-provided read model identifier.
                    definition = definition with { ReadModel = draftDefinition.Identifier };
                }

                if (readModelDefinition is null || readModelDefinition.Schemas.Count == 0)
                {
                    return new SaveProjectionResult
                    {
                        Errors = [new ProjectionDeclarationSyntaxError
                        {
                            Line = 1,
                            Column = 1,
                            Message = $"Read model '{definition.ReadModel}' not found"
                        }]
                    };
                }

                definition = definition with { ReadModel = readModelDefinition.Identifier, EventSequenceId = request.EventSequenceId };
                EnsurePublicSequence(definition);

                if (request.DraftReadModel is not null && draftDefinition is not null)
                {
                    var definitionToSave = draftDefinition with
                    {
                        ObserverIdentifier = definition.Identifier.Value,
                        ObserverType = ReadModelObserverType.Projection
                    };
                    await SaveReadModelDefinition(request.EventStore, definitionToSave);
                }

                // Check if a projection with the same identifier already exists
                var projectionsManager = grainFactory.GetGrain<IProjectionsManager>(request.EventStore);
                var existingProjections = await projectionsManager.GetProjectionDefinitions();
                var existingProjection = existingProjections.FirstOrDefault(p => p.Identifier == definition.Identifier);

                // If projection exists but targets a different read model, it's an update which is allowed
                // If no projection exists with this name but one exists for the same read model, check for conflicts
                if (existingProjection is null)
                {
                    var conflictingProjection = existingProjections.FirstOrDefault(p => p.ReadModel == definition.ReadModel);
                    if (conflictingProjection is not null)
                    {
                        return new SaveProjectionResult
                        {
                            Errors = [new ProjectionDeclarationSyntaxError
                            {
                                Line = 1,
                                Column = 1,
                                Message = $"A projection for read model '{definition.ReadModel}' already exists with identifier '{conflictingProjection.Identifier}'"
                            }]
                        };
                    }
                }

                await projectionsManager.Register([definition]);
                return new SaveProjectionResult();
            },
            errors => Task.FromResult(new SaveProjectionResult { Errors = errors.ToContract().Errors }));
    }

    static KernelRegistrationOutcome AdmissionOutcome(RegistrationIntentState state) => state switch
    {
        RegistrationIntentState.Applied => KernelRegistrationOutcome.Unchanged,
        RegistrationIntentState.Pending => KernelRegistrationOutcome.AcceptedPending,
        _ => KernelRegistrationOutcome.Failed
    };

    static void EnsurePublicSequence(Concepts.Projections.Definitions.ProjectionDefinition definition)
    {
        if (definition.EventSequenceId.IsSystemSequence()) throw SystemStoreGuard.RefusedException();
    }

    static ReadModelDefinition CreateDraftReadModelDefinition(DraftReadModelDefinition draft)
    {
        var identifier = string.IsNullOrWhiteSpace(draft.Identifier)
            ? $"draft-{Guid.NewGuid()}"
            : draft.Identifier;
        var displayName = string.IsNullOrWhiteSpace(draft.DisplayName)
            ? draft.ContainerName
            : draft.DisplayName;
        JsonSchema schema;

        if (string.IsNullOrEmpty(draft.Schema))
        {
            schema = new JsonSchema { Type = JsonObjectType.Object, Title = displayName };
        }
        else
        {
            try
            {
                schema = JsonSchema.FromJson(draft.Schema);
            }
            catch
            {
                // Fallback to basic schema if parsing fails
                schema = new JsonSchema { Type = JsonObjectType.Object, Title = displayName };
            }
        }

        if (string.IsNullOrEmpty(schema.Title))
        {
            schema.Title = displayName;
        }

        var schemas = new Dictionary<ReadModelGeneration, JsonSchema>
        {
            { ReadModelGeneration.First, schema }
        };

        return new ReadModelDefinition(
            identifier,
            draft.ContainerName,
            displayName,
            ReadModelOwner.Server,
            ReadModelSource.User,
            ReadModelObserverType.Projection,
            ReadModelObserverIdentifier.Unspecified,
            new Concepts.Sinks.SinkDefinition(Concepts.Sinks.SinkConfigurationId.None, WellKnownSinkTypes.MongoDB),
            schemas,
            []);
    }

    static ReadModelDefinition CreateInferredReadModelDefinition(
        string projectionName,
        IEnumerable<EventType> eventTypes,
        IEnumerable<EventTypeSchema> eventTypeSchemas)
    {
        var inferredSchema = InferSchema(eventTypes, eventTypeSchemas, projectionName);
        var identifier = new ReadModelIdentifier(projectionName);
        var schemas = new Dictionary<ReadModelGeneration, JsonSchema>
        {
            { ReadModelGeneration.First, inferredSchema }
        };

        return new ReadModelDefinition(
            identifier,
            projectionName,
            projectionName,
            ReadModelOwner.Server,
            ReadModelSource.User,
            ReadModelObserverType.Projection,
            ReadModelObserverIdentifier.Unspecified,
            new Concepts.Sinks.SinkDefinition(Concepts.Sinks.SinkConfigurationId.None, WellKnownSinkTypes.MongoDB),
            schemas,
            []);
    }

    /// <summary>
    /// Refuses saving with an inferred read model when the inferred schema cannot hold every target the projection writes.
    /// </summary>
    /// <param name="definition">The compiled projection definition.</param>
    /// <param name="inferredSchema">The read model schema inferred from the event properties.</param>
    /// <param name="displayName">The display name of the inferred read model.</param>
    /// <returns>A <see cref="SaveProjectionResult"/> with the refusal, or null when every target is covered.</returns>
    static SaveProjectionResult? RefuseUncoveredInferredTargets(Concepts.Projections.Definitions.ProjectionDefinition definition, JsonSchema inferredSchema, string displayName)
    {
        var uncovered = InferredReadModelCoverage.FindUncoveredTargets(definition, inferredSchema);
        if (uncovered.Count == 0)
        {
            return null;
        }

        return new SaveProjectionResult
        {
            Errors = [new ProjectionDeclarationSyntaxError
            {
                Line = 1,
                Column = 1,
                Message = $"Cannot infer read model '{displayName}' from the event properties: the projection writes {string.Join(", ", uncovered)}, which no event property provides. Create the read model type with these properties and target it with '=> <ReadModel>'."
            }]
        };
    }

    /// <summary>
    /// Builds a <see cref="JsonSchema"/> by aggregating properties from the supplied event type schemas.
    /// Properties are taken from the first event type that defines them; type compatibility is assumed to
    /// have been validated by the compiler before this method is called.
    /// </summary>
    /// <param name="eventTypes">The event types referenced in the projection.</param>
    /// <param name="eventTypeSchemas">All available event-type schemas for the event store.</param>
    /// <param name="title">The schema title (typically the projection or read model name).</param>
    /// <returns>An inferred <see cref="JsonSchema"/> with <see cref="JsonObjectType.Object"/> type.</returns>
    static JsonSchema InferSchema(
        IEnumerable<EventType> eventTypes,
        IEnumerable<EventTypeSchema> eventTypeSchemas,
        string title)
    {
        // Build the backing JSON directly: the Properties IDictionary setter does not synchronize additions.
        var properties = new JsonObject();
        var definitions = new JsonObject();
        var schema = new JsonSchema(new JsonObject { ["properties"] = properties, ["$defs"] = definitions }) { Type = JsonObjectType.Object, Title = title };

        // Track seen property names to take only the first occurrence of each.
        // Type compatibility is already validated by the compiler before reaching this point.
        var seenPropertyNames = new HashSet<string>(StringComparer.Ordinal);

        foreach (var eventType in eventTypes)
        {
            var eventTypeSchema = Cratis.Chronicle.Projections.Engine.EventTypeSchemasExtensions.SchemaFor(eventTypeSchemas, eventType);
            if (eventTypeSchema is null)
            {
                continue;
            }

            // Isolate each event's definitions so identical reference names from different events cannot collide.
            var definitionName = $"event{definitions.Count}";
            var referencePrefix = $"#/$defs/{definitionName}";
            definitions[definitionName] = CopyInferredSchemaNode(JsonNode.Parse(eventTypeSchema.Schema.ToJson()), eventTypeSchema.Schema, referencePrefix, [], false);
            foreach (var (name, prop) in eventTypeSchema.Schema.Properties)
            {
                if (seenPropertyNames.Add(name))
                {
                    properties[name] = CopyInferredSchemaNode(JsonNode.Parse(prop.ToJson()), eventTypeSchema.Schema, referencePrefix, [], true);
                }
            }
        }

        return schema;
    }

    static JsonNode? CopyInferredSchemaNode(JsonNode? node, JsonSchema sourceRoot, string referencePrefix, HashSet<string> resolvingReferences, bool resolveReferences)
    {
        if (node is JsonArray array)
        {
            return new JsonArray(array.Select(item => CopyInferredSchemaNode(item, sourceRoot, referencePrefix, resolvingReferences, resolveReferences)).ToArray());
        }

        if (node is not JsonObject source)
        {
            return node?.DeepClone();
        }

        var result = new JsonObject();
        var reference = source["$ref"]?.GetValue<string>();
        var resolved = false;
        if (resolveReferences && reference?.StartsWith('#') == true && resolvingReferences.Add(reference))
        {
            var referencedSchema = new JsonSchema(source, sourceRoot).Reference;
            if (referencedSchema is not null)
            {
                result = (JsonObject)CopyInferredSchemaNode(JsonNode.Parse(referencedSchema.ToJson()), sourceRoot, referencePrefix, resolvingReferences, true)!;
                resolved = true;
            }
            resolvingReferences.Remove(reference);
        }

        foreach (var (name, value) in source.Where(property => property.Key != "$ref" || !resolved))
        {
            // Recursive references remain references into the isolated source schema, not into the inferred root.
            result[name] = name switch
            {
                "$ref" when reference?.StartsWith('#') == true => JsonValue.Create(referencePrefix + reference[1..]),
                "properties" or "$defs" or "definitions" or "patternProperties" or "dependentSchemas" or "dependencies" when value is JsonObject schemas =>
                    new JsonObject(schemas.Select(property => new KeyValuePair<string, JsonNode?>(property.Key, CopyInferredSchemaNode(property.Value, sourceRoot, referencePrefix, resolvingReferences, resolveReferences)))),
                "items" or "additionalProperties" or "additionalItems" or "allOf" or "anyOf" or "oneOf" or "not" or "if" or "then" or "else" or "contains" or "propertyNames" or "unevaluatedItems" or "unevaluatedProperties" =>
                    CopyInferredSchemaNode(value, sourceRoot, referencePrefix, resolvingReferences, resolveReferences),
                _ => value?.DeepClone()
            };
        }

        if (resolveReferences && result["type"] is null)
        {
            var sourceSchema = new JsonSchema(source, sourceRoot);
            var effectiveSchema = sourceSchema.ActualTypeSchema;
            var scalarType = effectiveSchema.Type & ~JsonObjectType.Null;
            if (scalarType is JsonObjectType.String or JsonObjectType.Boolean or JsonObjectType.Integer or JsonObjectType.Number)
            {
                // Keep the composition, but expose its runtime scalar shape to schema-based conversion.
                var runtimeSchema = new JsonSchema(result) { Type = effectiveSchema.Type };
                runtimeSchema.Format ??= effectiveSchema.Format;
                if (sourceSchema.AnyOf.Any(branch => branch.ActualTypeSchema.Type.HasFlag(JsonObjectType.Null)))
                {
                    runtimeSchema.Type |= JsonObjectType.Null;
                }
            }
        }

        return result;
    }

    /// <summary>
    /// Carries the read model's key onto its previewed JSON.
    /// </summary>
    /// <param name="readModel">The projected read model, which the projection tagged with its key.</param>
    /// <param name="json">The read model converted to JSON against its schema.</param>
    /// <returns>The same JSON, with the key under the property the read side looks it up by.</returns>
    /// <remarks>
    /// A projection tags every read model it produces with the key it was projected for, but the
    /// conversion to JSON keeps only what the read model's schema declares - and a schema does not
    /// declare its own key. Preview results therefore reached the Workbench carrying no way to tell
    /// which instance a row came from, which is what left the Time Machine with nothing to look up.
    /// A materialized read model carries its key as <c language="csharp">_id</c> because that is what the sink writes,
    /// so preview uses the same name rather than inventing a second convention for the read side.
    /// </remarks>
    static JsonObject WithReadModelKey(ExpandoObject readModel, JsonObject json)
    {
        if (json.ContainsKey(ReadModelKeyProperty))
        {
            return json;
        }

        var properties = (IDictionary<string, object?>)readModel;
        var key = _projectedKeyPropertyNames
            .Select(name => properties.TryGetValue(name, out var value) ? value : null)
            .FirstOrDefault(value => value is not null);

        if (key is not null)
        {
            json[ReadModelKeyProperty] = JsonValue.Create(key.ToString());
        }

        return json;
    }

    /// <summary>
    /// Resolves the compliance subject for a previewed instance: an explicit <see cref="WellKnownProperties.Subject"/>
    /// when the projection already tagged one, otherwise the same key the instance was projected for.
    /// </summary>
    /// <param name="instance">The projected instance, as a property dictionary.</param>
    /// <returns>The resolved subject, or <see langword="null"/> when none could be found.</returns>
    static string? GetOrInferSubject(IDictionary<string, object?> instance)
    {
        if (instance.TryGetValue(WellKnownProperties.Subject, out var subject) && subject is not null)
        {
            return subject.ToString();
        }

        return _projectedKeyPropertyNames
            .Select(name => instance.TryGetValue(name, out var value) ? value : null)
            .FirstOrDefault(value => value is not null)
            ?.ToString();
    }

    async Task SaveReadModelDefinition(EventStoreName eventStore, ReadModelDefinition definition)
    {
        var manager = grainFactory.GetReadModelsManager(eventStore);
        var definitions = await manager.GetDefinitions();
        var existing = definitions.FirstOrDefault(_ => _.Identifier == definition.Identifier);
        if (existing is not null)
        {
            // A different sink type may not support the format used by the previous sink.
            if (string.Equals(existing.Sink.Type.Value, definition.Sink.Type.Value, StringComparison.OrdinalIgnoreCase))
            {
                definition = definition with { TimesOfDay = existing.TimesOfDay };
            }

            await manager.UpdateDefinition(definition);
        }
        else
        {
            await manager.RegisterSingle(definition);
        }
    }

    /// <summary>
    /// Decrypts PII fields in a set of previewed read model instances, projected directly from stored
    /// (encrypted) events.
    /// </summary>
    /// <param name="eventStore">The event store the events were projected from.</param>
    /// <param name="namespace">The namespace the events were projected from.</param>
    /// <param name="schema">The read model's schema, used to resolve which properties are PII.</param>
    /// <param name="instances">The projected instances to decrypt.</param>
    /// <returns>The instances with PII fields decrypted, in the same order.</returns>
    /// <remarks>
    /// Unlike a materialized read model, a previewed instance never passes through the projection engine's
    /// changeset pipeline that stamps <see cref="WellKnownProperties.Subject"/> for the compliance manager to
    /// key off - it is a plain projection of the requested events into a shape, produced on the fly for the
    /// Workbench. Its compliance subject has to be inferred here, the same way the Read Models views infer it
    /// for a directly-projected instance, so the encrypted PII fields the projection copied straight out of the
    /// events can be released before the preview reaches the client.
    /// </remarks>
    async Task<IEnumerable<ExpandoObject>> ReleaseComplianceForPreview(
        string eventStore,
        string @namespace,
        JsonSchema schema,
        IEnumerable<ExpandoObject> instances)
    {
        var released = new List<ExpandoObject>();
        foreach (var instance in instances)
        {
            var dictionary = (IDictionary<string, object?>)instance;
            var subject = GetOrInferSubject(dictionary);
            if (!string.IsNullOrWhiteSpace(subject))
            {
                dictionary[WellKnownProperties.Subject] = subject;
            }

            released.Add(await readModelsCompliance.Release(eventStore, @namespace, schema, instance));
        }

        return released;
    }

    async Task EnsureRegistrationAllowed(RegisterRequest request, CallContext context)
    {
        try
        {
            await SystemStoreGuard.EnsureNotSystem(context, new(request.EventStore), StoreAccess.Manage);
            foreach (var definition in request.Projections)
            {
                SystemStoreGuard.EnsureNotSystem(new(request.EventStore, definition.Identifier, definition.ReadModel, definition.EventSequenceId));
                if (EventSequenceIdExtensions.IsSystemSequence(definition.EventSequenceId)) throw SystemStoreGuard.RefusedException();
            }
        }
        catch
        {
            telemetry?.Outcome(RegistrationKind.Projections, KernelRegistrationOutcome.Refused);
            throw;
        }
    }

    void EnsurePublicSequences(Concepts.Projections.Definitions.ProjectionDefinition[] projections)
    {
        try
        {
            Array.ForEach(projections, EnsurePublicSequence);
        }
        catch (RpcException)
        {
            telemetry?.Outcome(RegistrationKind.Projections, KernelRegistrationOutcome.Refused);
            throw;
        }
    }

    async Task<bool> TryAdmit(string eventStore, string signature, ProjectionRegistrationSubmission submission)
    {
        if (!options.Value.Registration.AcceptAsynchronously)
        {
            return false;
        }

        RegistrationIntentState? state;
        using (RegistrationTelemetry.StartPhase(telemetry, RegistrationKind.Projections, RegistrationTelemetry.PhaseName.Admitting))
        {
            state = await TryAccept(eventStore, signature, submission);
        }

        if (state is { } accepted)
        {
            telemetry?.Outcome(RegistrationKind.Projections, AdmissionOutcome(accepted));
        }

        return state.HasValue;
    }

    async Task<RegistrationIntentState?> TryAccept(string eventStore, string signature, ProjectionRegistrationSubmission submission)
    {
        try
        {
            var acceptance = await grainFactory.GetGrain<IRegistrationInbox>(eventStore).AcceptProjections(signature, submission.Definitions, submission.FullSetOwner, submission.Registrant, submission.Version);
            return acceptance.State;
        }
        catch (Exception exception) when (IncompatibleSiloRelease.IsLikely(exception))
        {
            // A silo of the previous release has no inbox; the registration is applied before it is answered.
            return null;
        }
    }

    bool TryComputeSignature(ProjectionRegistrationSubmission submission, out string signature)
    {
        // Sharing is an optimization. A registration whose signature cannot be computed is registered as before.
        try
        {
            signature = submission.ComputeSignature();
            return true;
        }
        catch (Exception exception)
        {
            logger.FailedComputingRegistrationSignature(exception);
            signature = string.Empty;
            return false;
        }
    }

    async Task<SaveProjectionResult> SaveGraph(SaveProjectionRequest request, IStorage storage)
    {
        var eventTypeSchemas = await storage.GetEventStore(request.EventStore).EventTypes.GetLatestForAllEventTypes();
        var compileResult = languageService.CompileGraph(
            request.Declaration ?? string.Empty,
            Concepts.Projections.ProjectionOwner.Server,
            eventTypeSchemas,
            (Concepts.Observation.EventGenerationDelivery)request.GenerationDelivery);

        return await compileResult.Match(
            async graph =>
            {
                EnsurePublicSequence(graph.Projection);
                var definition = graph.Projection with { EventSequenceId = request.EventSequenceId };
                EnsurePublicSequence(definition);
                SystemStoreGuard.EnsureNotSystem(new(request.EventStore, definition.Identifier, definition.ReadModel, definition.EventSequenceId));

                await SaveReadModelDefinition(request.EventStore, graph.ReadModel with { ObserverIdentifier = definition.Identifier.Value });
                await grainFactory.GetGrain<IProjectionsManager>(request.EventStore).Register([definition]);
                return new SaveProjectionResult();
            },
            errors => Task.FromResult(new SaveProjectionResult { Errors = errors.ToContract().Errors }));
    }
}
