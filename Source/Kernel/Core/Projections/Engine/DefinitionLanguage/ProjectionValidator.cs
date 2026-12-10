// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Projections.Engine.Expressions.EventValues;
using Cratis.Chronicle.Projections.Engine.Expressions.Keys;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Projections;

namespace Cratis.Chronicle.Projections.Engine.DeclarationLanguage;

/// <summary>
/// Validates Screenplay projection syntax against read models and event type schemas.
/// </summary>
/// <param name="readModelDefinitions">Available read model definitions.</param>
/// <param name="eventTypeSchemas">Available event type schemas.</param>
/// <param name="generationDelivery">Whether event references and schemas must be generation-exact.</param>
public class ProjectionValidator(
    IEnumerable<ReadModelDefinition> readModelDefinitions,
    IEnumerable<EventTypeSchema> eventTypeSchemas,
    EventGenerationDelivery generationDelivery = EventGenerationDelivery.Compatibility)
{
    static readonly TypeFormats _templateTypeFormats = new();

    readonly Dictionary<ReadModelIdentifier, ReadModelDefinition> _readModelLookup = readModelDefinitions.DistinctBy(_ => _.Identifier).ToDictionary(_ => _.Identifier);
    readonly ILookup<EventTypeId, EventTypeSchema> _eventTypeLookup = eventTypeSchemas.DistinctBy(_ => _.Type).ToLookup(_ => _.Type.Id);

    /// <summary>Support by block type and projection level. Unlisted types are rejected.</summary>
    internal static IReadOnlyDictionary<Type, IReadOnlySet<ProjectionLevel>> ProjectionBlockSupport { get; } =
        new Dictionary<Type, IReadOnlySet<ProjectionLevel>>
        {
            [typeof(FromSyntax)] = new HashSet<ProjectionLevel> { ProjectionLevel.Root, ProjectionLevel.Children, ProjectionLevel.Nested, ProjectionLevel.NestedInChildren },
            [typeof(EverySyntax)] = new HashSet<ProjectionLevel> { ProjectionLevel.Root, ProjectionLevel.Children, ProjectionLevel.Nested, ProjectionLevel.NestedInChildren },
            [typeof(AllSyntax)] = new HashSet<ProjectionLevel> { ProjectionLevel.Root },
            [typeof(JoinSyntax)] = new HashSet<ProjectionLevel> { ProjectionLevel.Root, ProjectionLevel.Children, ProjectionLevel.Nested },
            [typeof(ChildrenSyntax)] = new HashSet<ProjectionLevel> { ProjectionLevel.Root, ProjectionLevel.Children },
            [typeof(NestedSyntax)] = new HashSet<ProjectionLevel> { ProjectionLevel.Root, ProjectionLevel.Children, ProjectionLevel.Nested, ProjectionLevel.NestedInChildren },
            [typeof(RemoveWithSyntax)] = new HashSet<ProjectionLevel> { ProjectionLevel.Root, ProjectionLevel.Children, ProjectionLevel.Nested, ProjectionLevel.NestedInChildren },
            [typeof(RemoveViaJoinSyntax)] = new HashSet<ProjectionLevel> { ProjectionLevel.Children },
            [typeof(ClearWithSyntax)] = new HashSet<ProjectionLevel> { ProjectionLevel.Nested, ProjectionLevel.NestedInChildren },
            [typeof(ProjectionVariantSyntax)] = new HashSet<ProjectionLevel>()
        };

    /// <summary>
    /// Validates a projection against the available read models and event type schemas.
    /// </summary>
    /// <param name="projection">The <see cref="ProjectionSyntax"/> to validate.</param>
    /// <param name="errors">The compiler errors collection to add errors to.</param>
    /// <returns>The read model schema if validation succeeds, null otherwise.</returns>
    public JsonSchema? Validate(ProjectionSyntax projection, CompilerErrors errors)
    {
        if (projection.ReadModel is null)
        {
            return ValidateAndInferSchema(projection, errors);
        }

        var readModelIdentifier = new ReadModelIdentifier(projection.ReadModel);

        if (!_readModelLookup.TryGetValue(readModelIdentifier, out var readModelDefinition))
        {
            errors.Add($"Read model '{readModelIdentifier}' not found{CompilerErrorSuggestions.ForReadModel(readModelIdentifier.Value, _readModelLookup.Values)}", projection.Location.Line, projection.Location.Column);
            return null;
        }

        var readModelSchema = readModelDefinition.GetSchemaForLatestGeneration();

        ValidateBlocks(projection, readModelSchema, errors);
        return readModelSchema;
    }

    /// <summary>
    /// Validates a projection without an explicit read model and infers the schema from event types.
    /// </summary>
    /// <param name="projection">The <see cref="ProjectionSyntax"/> to validate.</param>
    /// <param name="errors">The compiler errors collection to add errors to.</param>
    /// <returns>The inferred read model schema if validation succeeds, null otherwise.</returns>
    public JsonSchema? ValidateAndInferSchema(ProjectionSyntax projection, CompilerErrors errors)
    {
        var aggregatedEventProperties = new Dictionary<string, (JsonObjectType Type, string? Format)>(StringComparer.Ordinal);

        CollectEventProperties(projection.Blocks, aggregatedEventProperties, errors);

        if (errors.HasErrors)
        {
            return null;
        }

        var schema = new JsonSchema { Type = JsonObjectType.Object };
        foreach (var (name, (type, format)) in aggregatedEventProperties)
        {
            schema.Properties[name] = new JsonSchemaProperty { Type = type, Format = format };
        }

        ValidateFlatCompositeKeys(projection, errors);
        foreach (var key in RootFlatKeys(projection))
        {
            ValidateFlatCompositeKey(key, schema, errors);
        }

        if (projection.Key is CompositeKeySyntax { Type.Length: 0 } flatKey)
        {
            ValidateFlatCompositeKey(flatKey, schema, errors);
        }

        return schema;
    }

    /// <summary>
    /// Reports any block the projection definition visitor cannot lower, regardless of whether schemas are available.
    /// </summary>
    /// <param name="blocks">The projection blocks to check.</param>
    /// <param name="errors">The compiler errors collection to add errors to.</param>
    internal static void ValidateSupportedBlocks(IEnumerable<ProjectionBlockSyntax> blocks, CompilerErrors errors) =>
        ValidateSupportedBlocks(blocks, errors, ProjectionLevel.Root);

    static ExpressionSyntax? SetSource(MappingSyntax mapping) => mapping switch
    {
        SetMappingSyntax set => set.Source,
        SetOnceMappingSyntax setOnce => setOnce.Source,
        _ => null
    };

    static TemplateExpressionSyntax? FindTemplate(MappingSyntax mapping) => mapping switch
    {
        AddMappingSyntax add => add.Value as TemplateExpressionSyntax ?? add.Factor as TemplateExpressionSyntax,
        SubtractMappingSyntax subtract => subtract.Value as TemplateExpressionSyntax ?? subtract.Factor as TemplateExpressionSyntax,
        _ => SetSource(mapping) as TemplateExpressionSyntax
    };

    static void ValidateSupportedBlocks(IEnumerable<ProjectionBlockSyntax> blocks, CompilerErrors errors, ProjectionLevel level)
    {
        var seenEvents = new HashSet<string>(StringComparer.Ordinal);
        var seenJoinEvents = new HashSet<string>(StringComparer.Ordinal);
        var seenEveryOrAll = false;

        foreach (var block in blocks)
        {
            if (!ProjectionBlockSupport.TryGetValue(block.GetType(), out var supportedLevels))
            {
                errors.Add($"Projection block of type '{block.GetType().Name}' is not supported", block.Location.Line, block.Location.Column);
                continue;
            }

            if (!supportedLevels.Contains(level))
            {
                var message = block switch
                {
                    AllSyntax => "An 'all' block is only supported at the root; use a root 'all' with a dotted property path",
                    RemoveViaJoinSyntax when level == ProjectionLevel.Root => "'remove via join' at the root is not supported",
                    RemoveViaJoinSyntax => "'remove via join' inside 'nested' is not supported",
                    ChildrenSyntax => "'children' inside 'nested' is not supported",
                    JoinSyntax when level == ProjectionLevel.NestedInChildren => "'join' inside 'nested' under 'children' is not supported",
                    _ => $"Projection block of type '{block.GetType().Name}' is not supported"
                };
                errors.Add(message, block.Location.Line, block.Location.Column);
                continue;
            }

            switch (block)
            {
                case EverySyntax or AllSyntax:
                    if (seenEveryOrAll)
                    {
                        errors.Add("Only one 'every' or 'all' block is allowed at each level", block.Location.Line, block.Location.Column);
                    }
                    seenEveryOrAll = true;
                    foreach (var mapping in block is EverySyntax every ? every.Mappings : ((AllSyntax)block).Mappings)
                    {
                        if (FindTemplate(mapping) is { } template)
                        {
                            errors.Add(TemplateExpression.EveryOrAllNotSupported, template.Location.Line, template.Location.Column);
                        }
                    }

                    break;
                case FromSyntax from:
                    foreach (var eventSpec in from.Events)
                    {
                        CheckDuplicateEvent(eventSpec.Event, eventSpec.Location, seenEvents, errors);
                    }
                    break;
                case ChildrenSyntax children:
                    ValidateSupportedBlocks(children.Blocks, errors, ProjectionLevel.Children);
                    break;
                case NestedSyntax nested:
                    ValidateSupportedBlocks(nested.Blocks, errors, level is ProjectionLevel.Children or ProjectionLevel.NestedInChildren ? ProjectionLevel.NestedInChildren : ProjectionLevel.Nested);
                    break;
                case JoinSyntax join:
                    foreach (var joinEvent in join.Events)
                    {
                        CheckDuplicateEvent(joinEvent.Event, joinEvent.Location, seenJoinEvents, errors);
                    }
                    break;
                case RemoveWithSyntax removeWith:
                    CheckDuplicateEvent(removeWith.Event, removeWith.Location, seenEvents, errors);
                    break;
                case RemoveViaJoinSyntax removeViaJoin:
                    CheckDuplicateEvent(removeViaJoin.Event, removeViaJoin.Location, seenEvents, errors);
                    break;
                case ClearWithSyntax clearWith:
                    CheckDuplicateEvent(clearWith.Event, clearWith.Location, seenEvents, errors);
                    break;
            }
        }
    }

    static string LowercaseFirstLetter(string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return value;
        }
        return char.ToLowerInvariant(value[0]) + value[1..];
    }

    static bool IsFlat(CompositeKeySyntax? key) => key is { Type.Length: 0 };

    static IEnumerable<CompositeKeySyntax> RootFlatKeys(ProjectionSyntax projection) =>
        projection.Blocks.SelectMany<ProjectionBlockSyntax, CompositeKeySyntax?>(block => block switch
        {
            FromSyntax from => [from.Key as CompositeKeySyntax],
            RemoveWithSyntax removeWith => [removeWith.PartsKey],
            _ => []
        }).Where(IsFlat)!;

    static IEnumerable<CompositeKeySyntax> FlatKeysBelowRoot(IEnumerable<ProjectionBlockSyntax> blocks) =>
        blocks.SelectMany(block => block switch
        {
            ChildrenSyntax children => FlatKeysIn(children.Blocks),
            NestedSyntax nested => FlatKeysIn(nested.Blocks),
            _ => []
        });

    static IEnumerable<CompositeKeySyntax> FlatKeysIn(IEnumerable<ProjectionBlockSyntax> blocks) =>
        blocks.SelectMany<ProjectionBlockSyntax, CompositeKeySyntax?>(block => block switch
        {
            FromSyntax from => [from.Key as CompositeKeySyntax],
            RemoveWithSyntax removeWith => [removeWith.PartsKey],
            _ => []
        }).Where(IsFlat).Cast<CompositeKeySyntax>().Concat(FlatKeysBelowRoot(blocks));

    static string? FlatKeyPropertyError(JsonSchema readModelSchema, string name)
    {
        var property = readModelSchema.Properties.FirstOrDefault(_ => _.Key.Equals(name, StringComparison.Ordinal)).Value;
        if (property is null)
        {
            return $"Property '{name}' not found in the read model{CompilerErrorSuggestions.ForProperty(name, readModelSchema)}";
        }

        if (FlatCompositeKeyDefinition.IsProtectedProperty(property))
        {
            return $"Flat composite key part '{name}' cannot carry compliance or security metadata";
        }

        return FlatCompositeKeyDefinition.IsScalarProperty(property)
            ? null
            : $"Flat composite key part '{name}' must be a scalar property of the read model";
    }

    static void CheckDuplicateEvent(string eventName, SourceLocation location, HashSet<string> seenEvents, CompilerErrors errors)
    {
        if (!seenEvents.Add(eventName))
        {
            errors.Add($"Duplicate event type '{eventName}' - event types can only be used once at each level", location.Line, location.Column);
        }
    }

    static void ValidateTemplateTarget(JsonSchemaProperty target, CompilerErrors errors, MappingSyntax set)
    {
        if (!TemplateExpression.IsStringTarget(target, _templateTypeFormats))
        {
            errors.Add("Template expressions require a string target", set.Location.Line, set.Location.Column);
        }
    }

    void ValidateBlocks(ProjectionSyntax projection, JsonSchema readModelSchema, CompilerErrors errors)
    {
        if (projection.Key is CompositeKeySyntax projectionCompositeKey)
        {
            ValidateAnyCompositeKey(projectionCompositeKey, readModelSchema, errors);
        }

        ValidateFlatCompositeKeys(projection, errors);

        foreach (var block in projection.Blocks)
        {
            switch (block)
            {
                case FromSyntax from:
                    ValidateFrom(from, readModelSchema, errors);
                    break;
                case ChildrenSyntax children:
                    ValidateChildren(children, readModelSchema, errors);
                    break;
                case JoinSyntax join:
                    ValidateJoin(join, readModelSchema, errors);
                    break;
                case RemoveWithSyntax removeWith:
                    ValidateEventTypeExists(removeWith.Event, removeWith.Location, errors);
                    break;
                case RemoveViaJoinSyntax removeViaJoin:
                    ValidateEventTypeExists(removeViaJoin.Event, removeViaJoin.Location, errors);
                    break;
            }
        }
    }

    bool TryGetEventTypeSchema(EventType eventType, [NotNullWhen(true)] out EventTypeSchema? schema)
    {
        // A declaration names an event type by identifier, optionally with a generation, and events carry the content
        // of the highest generation they have - so the exact generation is used when named and stored, otherwise the
        // highest generation stored for the identifier.
        schema = _eventTypeLookup[eventType.Id].SchemaFor(eventType, generationDelivery);
        return schema is not null;
    }

    void ValidateEventTypeExists(string eventName, SourceLocation location, CompilerErrors errors)
    {
        var eventType = ProjectionEventTypeReference.Resolve(eventName, eventTypeSchemas, generationDelivery);

        if (!TryGetEventTypeSchema(eventType, out _))
        {
            errors.Add($"Event type '{eventType.Id}' not found", location.Line, location.Column);
        }
    }

    void ValidateFrom(FromSyntax from, JsonSchema readModelSchema, CompilerErrors errors)
    {
        if (from.Key is CompositeKeySyntax compositeKey)
        {
            ValidateAnyCompositeKey(compositeKey, readModelSchema, errors);
        }

        foreach (var eventSpec in from.Events)
        {
            var eventType = ProjectionEventTypeReference.Resolve(eventSpec.Event, eventTypeSchemas, generationDelivery);

            if (!TryGetEventTypeSchema(eventType, out var eventTypeSchema))
            {
                errors.Add($"Event type '{eventType.Id}' not found", eventSpec.Location.Line, eventSpec.Location.Column);
                continue;
            }

            ValidateMappings(from.Mappings, readModelSchema, eventTypeSchema.Schema, errors);
        }
    }

    void ValidateJoin(JoinSyntax join, JsonSchema readModelSchema, CompilerErrors errors)
    {
        foreach (var joinEvent in join.Events)
        {
            var eventType = ProjectionEventTypeReference.Resolve(joinEvent.Event, eventTypeSchemas, generationDelivery);

            if (!TryGetEventTypeSchema(eventType, out var eventTypeSchema))
            {
                errors.Add($"Event type '{eventType.Id}' not found", joinEvent.Location.Line, joinEvent.Location.Column);
                continue;
            }

            ValidateMappings(joinEvent.Mappings, readModelSchema, eventTypeSchema.Schema, errors);
        }
    }

    void ValidateChildren(ChildrenSyntax children, JsonSchema parentSchema, CompilerErrors errors)
    {
        var collectionPath = new PropertyPath(children.Property);

        if (!parentSchema.Properties.TryGetValue(collectionPath.Path, out var collectionProperty))
        {
            errors.Add($"Read model property '{collectionPath.Path}' not found{CompilerErrorSuggestions.ForProperty(collectionPath.Path, parentSchema)}", children.Location.Line, children.Location.Column);
            return;
        }

        if (!collectionProperty.Type.HasFlag(JsonObjectType.Array))
        {
            errors.Add($"Read model property '{collectionPath.Path}' is invalid: Expected array type", children.Location.Line, children.Location.Column);
            return;
        }

        var itemSchema = collectionProperty.Item?.ActualSchema;
        if (itemSchema is null)
        {
            errors.Add($"Read model property '{collectionPath.Path}' is invalid: Array must have item schema", children.Location.Line, children.Location.Column);
            return;
        }

        try
        {
            ChildrenOrderingValidation.Validate(new ProjectionId("declaration"), collectionPath, ConvertOrdering(children.Ordering), itemSchema);
        }
        catch (InvalidChildrenOrdering error)
        {
            errors.Add(error.Message, children.Location.Line, children.Location.Column);
        }

        foreach (var block in children.Blocks)
        {
            switch (block)
            {
                case FromSyntax from:
                    ValidateChildFrom(from, itemSchema, errors);
                    break;
                case ChildrenSyntax nestedChildren:
                    ValidateChildren(nestedChildren, itemSchema, errors);
                    break;
            }
        }
    }

    void ValidateChildFrom(FromSyntax from, JsonSchema itemSchema, CompilerErrors errors)
    {
        foreach (var eventSpec in from.Events)
        {
            var eventType = ProjectionEventTypeReference.Resolve(eventSpec.Event, eventTypeSchemas, generationDelivery);

            if (!TryGetEventTypeSchema(eventType, out var eventTypeSchema))
            {
                errors.Add($"Event type '{eventType.Id}' not found", eventSpec.Location.Line, eventSpec.Location.Column);
                continue;
            }

            ValidateMappings(from.Mappings, itemSchema, eventTypeSchema.Schema, errors);
        }
    }

    void ValidateMappings(IEnumerable<MappingSyntax> mappings, JsonSchema targetSchema, JsonSchema eventSchema, CompilerErrors errors)
    {
        foreach (var mapping in mappings)
        {
            ValidateDynamicKey(mapping, eventSchema, errors);
            switch (mapping)
            {
                case SetMappingSyntax:
                case SetOnceMappingSyntax:
                    ValidateSetMapping(mapping, targetSchema, eventSchema, errors);
                    break;
                case AddMappingSyntax add:
                    ValidatePropertyExists(add.Property, targetSchema, errors, add);
                    ValidateEventPropertyExists(add.Value, eventSchema, errors);
                    ValidateFactor(add.Value, add.Factor, eventSchema, errors);
                    break;
                case SubtractMappingSyntax subtract:
                    ValidatePropertyExists(subtract.Property, targetSchema, errors, subtract);
                    ValidateEventPropertyExists(subtract.Value, eventSchema, errors);
                    ValidateFactor(subtract.Value, subtract.Factor, eventSchema, errors);
                    break;
                case RemoveKeyMappingSyntax:
                case ClearMappingSyntax:
                case CountMappingSyntax:
                case IncrementMappingSyntax:
                case DecrementMappingSyntax:
                    ValidatePropertyExists(mapping.Property, targetSchema, errors, mapping);
                    break;

                // Every mapping the language can express is handled above. A kind that reaches here is one a newer
                // Screenplay parses and this validator does not know, and skipping it silently would let it through
                // unvalidated to the visitor, which throws UnsupportedProjectionSyntax. Report it as a compiler
                // error instead, so it comes back as a diagnostic on the declaration rather than as an exception.
                default:
                    errors.Add($"Mapping of type '{mapping.GetType().Name}' is not supported", mapping.Location.Line, mapping.Location.Column);
                    break;
            }
        }
    }

    void ValidatePropertyExists(string propertyName, JsonSchema targetSchema, CompilerErrors errors, MappingSyntax mapping)
    {
        if (!TryResolveProperty(targetSchema, propertyName, out _))
        {
            errors.Add($"Read model property '{propertyName}' not found{CompilerErrorSuggestions.ForProperty(propertyName, targetSchema)}", mapping.Location.Line, mapping.Location.Column);
        }
    }

    Cratis.Chronicle.Changes.ChildrenOrdering? ConvertOrdering(ChildrenOrderingSyntax? ordering) => ordering is { Placement: ChildrenPlacement.Sorted }
        ? new(Cratis.Chronicle.Changes.ChildrenPlacement.Sorted, new PropertyPath(ordering.SortBy!), ordering.Direction == ChildrenSortDirection.Descending ? Cratis.Chronicle.Changes.SortDirection.Descending : Cratis.Chronicle.Changes.SortDirection.Ascending)
        : null;

    bool TryResolveDictionaryValue(JsonSchema schema, string path, out JsonSchemaProperty property)
    {
        property = null!;
        if (!DynamicMappingTarget.TryRead(path, out var container, out _, out _)) return false;
        if (!TryResolveProperty(schema, container, out var dictionary)) return false;
        if (dictionary.ActualSchema.AdditionalPropertiesSchema is not { } valueSchema) return false;

        property = valueSchema as JsonSchemaProperty ?? new JsonSchemaProperty { Type = valueSchema.ActualSchema.Type, Format = valueSchema.ActualSchema.Format };
        return true;
    }

    void ValidateDynamicKey(MappingSyntax mapping, JsonSchema eventSchema, CompilerErrors errors)
    {
        if (!DynamicMappingTarget.TryRead(mapping.Property, out _, out var source, out var key)) return;
        if (source != "$eventContent") return;
        if (!TryResolveProperty(eventSchema, key, out _))
        {
            errors.Add($"Event property '{key}' not found", mapping.Location.Line, mapping.Location.Column);
        }
    }

    void ValidateFactor(ExpressionSyntax value, ExpressionSyntax? factor, JsonSchema eventSchema, CompilerErrors errors)
    {
        if (factor is null) return;
        ValidateNumericOperand(value, eventSchema, errors);
        ValidateNumericOperand(factor, eventSchema, errors);
    }

    void ValidateNumericOperand(ExpressionSyntax value, JsonSchema eventSchema, CompilerErrors errors)
    {
        ValidateEventPropertyExists(value, eventSchema, errors);
        var isNumeric = value switch
        {
            PathExpressionSyntax path => TryResolveProperty(eventSchema, path.Path, out var property) &&
                (property.ActualSchema.Type & (JsonObjectType.Integer | JsonObjectType.Number)) != JsonObjectType.None,
            LiteralExpressionSyntax literal => literal.Value is sbyte or byte or short or ushort or int or uint or long or ulong or float or double or decimal,
            _ => true
        };
        if (!isNumeric) errors.Add("Arithmetic factors require numeric operands", value.Location.Line, value.Location.Column);
    }

    void ValidateEventPropertyExists(ExpressionSyntax value, JsonSchema eventSchema, CompilerErrors errors)
    {
        if (value is PathExpressionSyntax path && !TryResolveProperty(eventSchema, path.Path, out _))
        {
            errors.Add($"Event property '{path.Path}' not found{CompilerErrorSuggestions.ForProperty(path.Path, eventSchema)}", value.Location.Line, value.Location.Column);
        }
    }

    void ValidateTemplateParts(TemplateExpressionSyntax template, JsonSchema eventSchema, CompilerErrors errors)
    {
        foreach (var part in template.Parts.OfType<TemplateInterpolationSyntax>())
        {
            if (part.Expression is TemplateExpressionSyntax)
            {
                errors.Add("Nested template expressions are not supported", part.Location.Line, part.Location.Column);
            }
            else if ((part.Expression is PathExpressionSyntax path &&
                     TryResolveProperty(eventSchema, path.Path, out var property) &&
                     !TemplateExpression.IsScalarProperty(property, _templateTypeFormats)) ||
                     (part.Expression is EventContextExpressionSyntax context && !TemplateExpression.IsScalarContextPath(context.Path)) ||
                     part.Expression is CausedByExpressionSyntax { Property: null })
            {
                errors.Add("Template parts must be scalar values", part.Location.Line, part.Location.Column);
            }
            else
            {
                ValidateEventPropertyExists(part.Expression, eventSchema, errors);
            }
        }
    }

    void ValidateSetMapping(MappingSyntax set, JsonSchema targetSchema, JsonSchema eventSchema, CompilerErrors errors)
    {
        var source = SetSource(set) ?? throw new UnsupportedProjectionSyntax(set);
        var targetPath = set.Property;

        if (!TryResolveProperty(targetSchema, targetPath, out var targetProperty))
        {
            errors.Add($"Read model property '{targetPath}' not found{CompilerErrorSuggestions.ForProperty(targetPath, targetSchema)}", set.Location.Line, set.Location.Column);
            return;
        }

        if (source is TemplateExpressionSyntax template)
        {
            ValidateTemplateTarget(targetProperty, errors, set);
            ValidateTemplateParts(template, eventSchema, errors);
            return;
        }

        if (source is PathExpressionSyntax path)
        {
            ValidateSetPath(path, targetProperty, eventSchema, errors, set);
        }
    }

    void ValidateSetPath(PathExpressionSyntax path, JsonSchemaProperty targetProperty, JsonSchema eventSchema, CompilerErrors errors, MappingSyntax set)
    {
        var sourcePath = path.Path;
        if (!TryResolveProperty(eventSchema, sourcePath, out var sourceProperty))
        {
            errors.Add($"Event property '{sourcePath}' not found{CompilerErrorSuggestions.ForProperty(sourcePath, eventSchema)}", set.Location.Line, set.Location.Column);
            return;
        }

        if (!AreTypesCompatible(targetProperty.ActualSchema.Type, sourceProperty.ActualSchema.Type))
        {
            errors.Add($"Type mismatch: Cannot assign '{sourcePath}' of type '{sourceProperty.Type}' to '{set.Property}' of type '{targetProperty.Type}'", set.Location.Line, set.Location.Column);
        }
    }

    bool TryResolveProperty(JsonSchema schema, string path, out JsonSchemaProperty property)
    {
        property = null!;
        if (path.Contains(".$", StringComparison.Ordinal))
        {
            return TryResolveDictionaryValue(schema, path, out property);
        }

        var parts = path.Split('.');
        var currentSchema = schema;

        foreach (var part in parts)
        {
            if (!currentSchema.Properties.TryGetValue(part, out var prop))
            {
                return false;
            }

            property = prop;

            // If this isn't the last part, navigate to the nested schema. A nullable object carries the Null flag
            // alongside Object, so this has to test the flag rather than compare - otherwise no path through a
            // nullable nested object resolves, and every nested object a projection can clear is nullable.
            if (part != parts[^1])
            {
                if (prop.ActualSchema.Type.HasFlag(JsonObjectType.Object))
                {
                    currentSchema = prop.ActualSchema;
                }
                else
                {
                    return false;
                }
            }
        }

        return true;
    }

    void ValidateAnyCompositeKey(CompositeKeySyntax compositeKey, JsonSchema readModelSchema, CompilerErrors errors)
    {
        if (IsFlat(compositeKey))
        {
            ValidateFlatCompositeKey(compositeKey, readModelSchema, errors);
        }
        else
        {
            ValidateCompositeKey(compositeKey, readModelSchema, errors);
        }
    }

    void ValidateFlatCompositeKeys(ProjectionSyntax projection, CompilerErrors errors)
    {
        foreach (var below in FlatKeysBelowRoot(projection.Blocks))
        {
            errors.Add("A flat composite key identifies the root read model; it cannot be used in children, joins or nested scopes", below.Location.Line, below.Location.Column);
        }

        var rootKeys = RootFlatKeys(projection).ToArray();
        var isFlat = rootKeys.Length > 0 || IsFlat(projection.Key as CompositeKeySyntax);
        if (!isFlat)
        {
            return;
        }

        var expected = rootKeys.FirstOrDefault();
        foreach (var other in rootKeys.Skip(1))
        {
            if (!other.Parts.Select(_ => _.Property).ToHashSet(StringComparer.Ordinal).SetEquals(expected!.Parts.Select(_ => _.Property)))
            {
                errors.Add("Every root handler of a flat composite key must supply the same parts", other.Location.Line, other.Location.Column);
            }
        }

        foreach (var block in projection.Blocks)
        {
            switch (block)
            {
                case FromSyntax { Key: not CompositeKeySyntax { Type.Length: 0 } } from:
                    errors.Add("A projection identified by a flat composite key needs the key parts in every root from", from.Location.Line, from.Location.Column);
                    break;
                case RemoveWithSyntax { PartsKey: null } removeWith:
                    errors.Add("A projection identified by a flat composite key needs the key parts in every root remove with", removeWith.Location.Line, removeWith.Location.Column);
                    break;
                case RemoveViaJoinSyntax or ClearWithSyntax or JoinSyntax or ChildrenSyntax or NestedSyntax or EverySyntax or AllSyntax:
                    errors.Add($"'{block.GetType().Name}' is not supported in a projection identified by a flat composite key", block.Location.Line, block.Location.Column);
                    break;
            }
        }
    }

    void ValidateFlatCompositeKey(CompositeKeySyntax compositeKey, JsonSchema readModelSchema, CompilerErrors errors)
    {
        var parts = compositeKey.Parts.ToArray();
        if (parts.Length < FlatCompositeKeyExpression.MinimumParts)
        {
            errors.Add($"A flat composite key needs at least {FlatCompositeKeyExpression.MinimumParts} parts", compositeKey.Location.Line, compositeKey.Location.Column);
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var part in parts)
        {
            if (!seen.Add(part.Property))
            {
                errors.Add($"Key part '{part.Property}' is given more than once", part.Location.Line, part.Location.Column);
                continue;
            }

            if (part.Property.StartsWith('_') || part.Property.Equals("id", StringComparison.OrdinalIgnoreCase) || part.Property.Contains('.'))
            {
                errors.Add($"'{part.Property}' is not supported as a flat composite key part; use a simple root property name that is not 'id' and does not start with '_'", part.Location.Line, part.Location.Column);
                continue;
            }

            if (FlatKeyPropertyError(readModelSchema, part.Property) is { } propertyError)
            {
                errors.Add(propertyError, part.Location.Line, part.Location.Column);
                continue;
            }

            if (part.Expression is not (PathExpressionSyntax or EventContextExpressionSyntax or EventSourceIdExpressionSyntax or CausedByExpressionSyntax or LiteralExpressionSyntax))
            {
                errors.Add($"Expression type '{part.Expression.GetType().Name}' is not supported in composite keys", part.Location.Line, part.Location.Column);
            }
        }
    }

    void ValidateCompositeKey(CompositeKeySyntax compositeKey, JsonSchema readModelSchema, CompilerErrors errors)
    {
        var typeName = compositeKey.Type;

        // The Id schema identifies the key being generated. Two unrelated CLR types can share a short
        // name and title, so a property named after the type (or a title search) must not win over Id.
        JsonSchema? keySchema = null;
        var idProperty = readModelSchema.Properties.FirstOrDefault(_ => _.Key.Equals("id", StringComparison.OrdinalIgnoreCase)).Value;
        if (idProperty is not null)
        {
            var idSchema = idProperty.OneOf.Select(_ => _.ActualSchema).FirstOrDefault(_ => _.Type.HasFlag(JsonObjectType.Object))
                ?? idProperty.ActualSchema;
            var namedId = string.Equals(idSchema.Title, typeName, StringComparison.Ordinal) ||
                string.Equals(idProperty.Title, typeName, StringComparison.Ordinal) ||
                ((idProperty.HasReference || idProperty.OneOf.Concat(idProperty.AllOf).Any(_ => _.HasReference)) &&
                    CompositeKeyTypeName.From(readModelSchema) == typeName);
            if (namedId)
            {
                keySchema = idSchema;
            }
        }

        // Legacy declarations can name a key type not used as the read model's Id.
        if (keySchema is null && readModelSchema.Definitions.TryGetValue(typeName, out var definedType))
        {
            keySchema = definedType;
        }

        // If not in definitions, check if it's a property in the read model (camelCase)
        else if (keySchema is null)
        {
            var camelCaseTypeName = LowercaseFirstLetter(typeName);
            if (readModelSchema.Properties.TryGetValue(camelCaseTypeName, out var keyProperty))
            {
                keySchema = keyProperty.OneOf.Select(_ => _.ActualSchema).FirstOrDefault(_ => _.Type.HasFlag(JsonObjectType.Object))
                    ?? keyProperty.ActualSchema;
            }
            else
            {
                // Fallback: search for a property whose schema title matches the type name.
                // This handles cases where the property name differs from the type name
                // (e.g., property "key" of type "KeywordKey").
                keySchema = readModelSchema.Properties.Values
                    .SelectMany(property => property.OneOf.Count > 0 ? property.OneOf.Select(_ => _.ActualSchema) : [property.ActualSchema])
                    .FirstOrDefault(schema => string.Equals(schema.Title, typeName, StringComparison.Ordinal));
            }
        }

        if (keySchema is null)
        {
            errors.Add($"Composite key type '{typeName}' not found in read model schema", compositeKey.Location.Line, compositeKey.Location.Column);
            return;
        }

        // Validate that it's a complex type (object)
        // Note: Nullable types might have JsonObjectType.Null flag set along with Object
        // Also, some schemas might not have Type set but have Properties, which indicates it's an object
        var isObject = keySchema.Type.HasFlag(JsonObjectType.Object) ||
                      (keySchema.Properties.Count > 0 && keySchema.Type == JsonObjectType.None);

        if (!isObject)
        {
            errors.Add($"Composite key type '{typeName}' must be a complex type (object) in the read model schema", compositeKey.Location.Line, compositeKey.Location.Column);
            return;
        }

        // Validate each key part
        foreach (var part in compositeKey.Parts)
        {
            // Validate that the property exists in the composite key type schema
            if (!keySchema.Properties.ContainsKey(part.Property))
            {
                errors.Add($"Property '{part.Property}' not found in composite key type '{typeName}'{CompilerErrorSuggestions.ForProperty(part.Property, keySchema)}", part.Location.Line, part.Location.Column);
                continue;
            }

            // Composite keys only support simple assignment expressions (key = value)
            // Validate expression type is supported
            switch (part.Expression)
            {
                case PathExpressionSyntax:
                case EventContextExpressionSyntax:
                case EventSourceIdExpressionSyntax:
                case CausedByExpressionSyntax:
                case LiteralExpressionSyntax:
                    // These are valid for composite keys
                    break;
                case TemplateExpressionSyntax:
                    errors.Add("Template expressions are not supported in composite keys. Use simple expressions only.", part.Location.Line, part.Location.Column);
                    continue;
                default:
                    errors.Add($"Expression type '{part.Expression.GetType().Name}' is not supported in composite keys", part.Location.Line, part.Location.Column);
                    continue;
            }
        }
    }

    bool AreTypesCompatible(JsonObjectType targetType, JsonObjectType sourceType)
    {
        // Exact match
        if (targetType == sourceType)
        {
            return true;
        }

        // If target is nullable (has Null flag), check if source type (without null) is compatible
        if (targetType.HasFlag(JsonObjectType.Null))
        {
            var targetWithoutNull = targetType & ~JsonObjectType.Null;
            if (targetWithoutNull == sourceType)
            {
                return true;
            }

            // Check numeric compatibility for nullable targets
            var numericTypes = new[] { JsonObjectType.Integer, JsonObjectType.Number };
            if (numericTypes.Contains(targetWithoutNull) && numericTypes.Contains(sourceType))
            {
                return true;
            }
        }

        // Allow numeric conversions
        var numericTypesForNonNullable = new[] { JsonObjectType.Integer, JsonObjectType.Number };
        return numericTypesForNonNullable.Contains(targetType) && numericTypesForNonNullable.Contains(sourceType);
    }

    void CollectEventProperties(
        IEnumerable<ProjectionBlockSyntax> blocks,
        Dictionary<string, (JsonObjectType Type, string? Format)> aggregatedEventProperties,
        CompilerErrors errors)
    {
        foreach (var block in blocks)
        {
            switch (block)
            {
                case FromSyntax from:
                    foreach (var eventSpec in from.Events)
                    {
                        CollectEventTypeProperties(eventSpec, aggregatedEventProperties, errors);
                    }
                    break;
                case RemoveWithSyntax removeWith:
                    ValidateEventTypeExists(removeWith.Event, removeWith.Location, errors);
                    break;
                case RemoveViaJoinSyntax removeViaJoin:
                    ValidateEventTypeExists(removeViaJoin.Event, removeViaJoin.Location, errors);
                    break;
            }
        }
    }

    void CollectEventTypeProperties(
        EventSpecSyntax eventSpec,
        Dictionary<string, (JsonObjectType Type, string? Format)> aggregatedEventProperties,
        CompilerErrors errors)
    {
        var eventType = ProjectionEventTypeReference.Resolve(eventSpec.Event, eventTypeSchemas, generationDelivery);

        if (!TryGetEventTypeSchema(eventType, out var eventTypeSchema))
        {
            errors.Add($"Event type '{eventType.Id}' not found", eventSpec.Location.Line, eventSpec.Location.Column);
            return;
        }

        foreach (var (name, prop) in eventTypeSchema.Schema.Properties)
        {
            var propType = prop.ActualTypeSchema?.Type ?? prop.Type;
            var propFormat = prop.Format;

            if (aggregatedEventProperties.TryGetValue(name, out var existing))
            {
                // Check type compatibility between events that share property names.
                // Two properties are incompatible when their base types differ; format differences
                // (e.g. date-time vs plain string) are also considered incompatible.
                if (!AreTypesCompatible(existing.Type, propType) ||
                    (existing.Format?.TrimEnd('?') ?? string.Empty) != (propFormat?.TrimEnd('?') ?? string.Empty))
                {
                    errors.Add(
                        $"Property '{name}' has incompatible types across events: '{existing.Type}' (format: '{existing.Format}') vs '{propType}' (format: '{propFormat}')",
                        eventSpec.Location.Line,
                        eventSpec.Location.Column);
                }
            }
            else
            {
                aggregatedEventProperties[name] = (propType, propFormat);
            }
        }
    }
}
