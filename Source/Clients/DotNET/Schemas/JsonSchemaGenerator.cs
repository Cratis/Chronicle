// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Schema;
using System.Text.Json.Serialization.Metadata;
using Cratis.Chronicle.Compliance;
using Cratis.Chronicle.Confidentiality;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.ProtectedValues;
using Cratis.Geospatial;
using Cratis.Json;
using Cratis.Reflection;
using Cratis.Serialization;
using Cratis.Types;

namespace Cratis.Chronicle.Schemas;

/// <summary>
/// Represents an implementation of <see cref="IJsonSchemaGenerator"/>.
/// </summary>
[Singleton]
public partial class JsonSchemaGenerator : IJsonSchemaGenerator
{
    static FieldInfo? _paramDefaultValueField;

    readonly ConcurrentDictionary<Type, JsonSchema> _schemasByType = new();
    readonly ConcurrentDictionary<Type, JsonSchema> _readModelSchemasByType = new();
    readonly ConcurrentDictionary<Type, JsonSchema> _legacySchemasByType = new();
    readonly JsonSerializerOptions _serializerOptions;
    readonly JsonSchemaExporterOptions _exporterOptions;
    readonly JsonSchemaExporterOptions _preciseEventExporterOptions;
    readonly JsonSchemaExporterOptions _readModelExporterOptions;
    readonly IComplianceMetadataResolver _metadataResolver;
    readonly ISecurityMetadataResolver _securityMetadataResolver;
    readonly IDerivedTypes _derivedTypes;
    readonly TypeFormats _typeFormats;

    /// <summary>
    /// Initializes a new instance of the <see cref="JsonSchemaGenerator"/> class.
    /// </summary>
    /// <param name="metadataResolver"><see cref="IComplianceMetadataResolver"/> for resolving metadata.</param>
    /// <param name="namingPolicy"><see cref="INamingPolicy"/> to use for converting names during serialization.</param>
    /// <param name="derivedTypes"><see cref="IDerivedTypes"/> used to recognize polymorphic base types adorned with <see cref="DerivedTypeAttribute"/>. Defaults to the derived types of the current type universe.</param>
    /// <remarks>
    /// Preserves the pre-<c language="csharp">[Encrypted]</c> construction shape exactly - an instance built this way never
    /// resolves or writes security metadata, because it has no provider to resolve it from. Use the overload
    /// taking an <see cref="ISecurityMetadataResolver"/> for a generator that resolves both.
    /// </remarks>
    public JsonSchemaGenerator(IComplianceMetadataResolver metadataResolver, INamingPolicy namingPolicy, IDerivedTypes? derivedTypes = null)
        : this(metadataResolver, new SecurityMetadataResolver(new KnownInstancesOf<ICanProvideSecurityMetadataForType>(), new KnownInstancesOf<ICanProvideSecurityMetadataForProperty>()), namingPolicy, derivedTypes)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="JsonSchemaGenerator"/> class.
    /// </summary>
    /// <param name="metadataResolver"><see cref="IComplianceMetadataResolver"/> for resolving metadata.</param>
    /// <param name="securityMetadataResolver"><see cref="ISecurityMetadataResolver"/> for resolving security metadata - required. Security metadata is never optional: a schema that carries an <c language="csharp">[Encrypted]</c> value is resolved through this exactly as unconditionally as a <c language="csharp">[PII]</c> value is resolved through <paramref name="metadataResolver"/>.</param>
    /// <param name="namingPolicy"><see cref="INamingPolicy"/> to use for converting names during serialization.</param>
    /// <param name="derivedTypes"><see cref="IDerivedTypes"/> used to recognize polymorphic base types adorned with <see cref="DerivedTypeAttribute"/>. Defaults to the derived types of the current type universe.</param>
    public JsonSchemaGenerator(IComplianceMetadataResolver metadataResolver, ISecurityMetadataResolver securityMetadataResolver, INamingPolicy namingPolicy, IDerivedTypes? derivedTypes = null)
    {
        _metadataResolver = metadataResolver;
        _securityMetadataResolver = securityMetadataResolver;
        _derivedTypes = derivedTypes ?? TypeUniverse.CurrentDerivedTypes();
        _typeFormats = new TypeFormats();

        var resolver = new DefaultJsonTypeInfoResolver();
        resolver.Modifiers.Add(FixStructDefaultValues);

        _serializerOptions = new JsonSerializerOptions
        {
            PropertyNamingPolicy = namingPolicy.JsonPropertyNamingPolicy,
            TypeInfoResolver = resolver,
            Converters =
            {
                new EnumerableConceptAsJsonConverterFactory(),
                new ConceptAsJsonConverterFactory()
            }
        };

        _exporterOptions = new JsonSchemaExporterOptions
        {
            TreatNullObliviousAsNonNullable = true,
            TransformSchemaNode = (context, schema) => TransformNode(context, schema, restorePropertiesWithDefaultValues: false)
        };

        _preciseEventExporterOptions = new JsonSchemaExporterOptions
        {
            TreatNullObliviousAsNonNullable = true,
            TransformSchemaNode = (context, schema) => TransformNode(context, schema, restorePropertiesWithDefaultValues: true)
        };

        _readModelExporterOptions = new JsonSchemaExporterOptions
        {
            TreatNullObliviousAsNonNullable = true,
            TransformSchemaNode = TransformReadModelNode
        };
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The schema for a type is generated once and then handed out for every subsequent request. Generating one walks
    /// the whole type graph reflectively - every property, its nullability, its compliance metadata and any derived
    /// types - which is work that cannot change while the process is running, because the answer is a function of the
    /// CLR type alone.
    /// <para>
    /// Without the memo this is recomputed per call, and the callers that matter call it per *instance* rather than per
    /// type: the read model compliance release pass asks for the schema once for every instance it releases, so serving
    /// a collection of a thousand read models generated the same schema a thousand times - measured at roughly a
    /// quarter of a second of pure waste for a read model of moderate size, on every emission of an observable query,
    /// for every subscriber.
    /// </para>
    /// <para>
    /// Sharing one instance is consistent with how a <see cref="JsonSchema"/> is already treated everywhere else: the
    /// client's event-type schemas are cached and read concurrently on the same assumption, that a schema is
    /// effectively immutable once built. Its own derived answers are memoized internally with release semantics, so
    /// concurrent readers of a shared instance are safe.
    /// </para>
    /// </remarks>
    public JsonSchema Generate(Type type) =>
        _schemasByType.GetOrAdd(
            type,
            static (typeToGenerate, generator) =>
            {
                var node = generator._serializerOptions.GetJsonSchemaAsNode(typeToGenerate, generator._preciseEventExporterOptions);
                return new JsonSchema(node.AsObject());
            },
            this);

    /// <inheritdoc/>
    public JsonSchema GenerateForReadModel(Type type) =>
        _readModelSchemasByType.GetOrAdd(
            type,
            static (typeToGenerate, generator) =>
            {
                var node = generator._serializerOptions.GetJsonSchemaAsNode(typeToGenerate, generator._readModelExporterOptions);
                return new JsonSchema(node.AsObject());
            },
            this);

    /// <inheritdoc/>
    /// <remarks>
    /// Preserves the default-only shape used by kernels that do not advertise precise event type schemas.
    /// This representation is only used when registering against those kernels, not for read models.
    /// </remarks>
    public JsonSchema GenerateLegacyEventType(Type type) =>
        _legacySchemasByType.GetOrAdd(
            type,
            static (typeToGenerate, generator) =>
            {
                var node = generator._serializerOptions.GetJsonSchemaAsNode(typeToGenerate, generator._exporterOptions);
                return new JsonSchema(node.AsObject());
            },
            this);

    static FieldInfo GetParameterDefaultValueField(JsonParameterInfo paramInfo)
    {
        if (_paramDefaultValueField is not null) return _paramDefaultValueField;

        var type = paramInfo.GetType();
        while (type is not null)
        {
            var field = type.GetField(
                "<DefaultValue>k__BackingField",
                BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly);

            if (field is not null)
            {
                _paramDefaultValueField = field;
                return field;
            }

            type = type.BaseType;
        }

        throw new InvalidOperationException("Could not find DefaultValue backing field on JsonParameterInfo.");
    }

    static void FixStructDefaultValues(JsonTypeInfo typeInfo)
    {
        if (typeInfo.Kind != JsonTypeInfoKind.Object) return;

        foreach (var property in typeInfo.Properties)
        {
            if (property.AssociatedParameter is not { HasDefaultValue: true, DefaultValue: null } paramInfo)
                continue;
            if (!paramInfo.ParameterType.IsValueType)
                continue;
            if (Nullable.GetUnderlyingType(paramInfo.ParameterType) is not null)
                continue;

            var field = GetParameterDefaultValueField(paramInfo);
            field.SetValue(paramInfo, Activator.CreateInstance(paramInfo.ParameterType));
        }
    }

    static void AddComplianceMetadata(JsonObject schema, IEnumerable<ComplianceMetadata> metadata, string property = "") =>
        AddSchemaMetadata(schema, SchemaMetadataCategory.Compliance, metadata.Select(item => (item.MetadataType.Value, item.Details)), property);

    /// <summary>
    /// Adds security metadata to a schema node, descending into an object's properties for the same reason
    /// <see cref="AddComplianceMetadata"/> does - security is applied per value, not per container.
    /// </summary>
    /// <param name="schema">The schema node to add to.</param>
    /// <param name="metadata">The <see cref="SecurityMetadata"/> to add.</param>
    /// <param name="property">The property carrying the metadata, when available.</param>
    static void AddSecurityMetadata(JsonObject schema, IEnumerable<SecurityMetadata> metadata, string property = "") =>
        AddSchemaMetadata(schema, SchemaMetadataCategory.Security, metadata.Select(item => (item.MetadataType.Value, item.Details.Value)), property);

    /// <summary>
    /// Adds schema metadata for a given <see cref="SchemaMetadataCategory"/> to a schema node, descending into an
    /// object's properties so that the metadata always lands on the leaves that actually hold a value.
    /// </summary>
    /// <param name="schema">The schema node to add to.</param>
    /// <param name="category">The <see cref="SchemaMetadataCategory"/> the metadata belongs to.</param>
    /// <param name="metadata">The metadata type/details pairs to add.</param>
    /// <param name="property">The property carrying the metadata, when available.</param>
    /// <remarks>
    /// A schema metadata marker can be declared on something that is not a single value: a <c language="csharp">[PII]</c>
    /// or <c language="csharp">[Encrypted]</c> attribute on a composite value-object type, or on a property whose type
    /// is such an object. Both are applied per value, so leaving the marker on the container would make Chronicle
    /// hand the whole JSON object to the value handler and store one opaque ciphertext string where the schema
    /// still says "object". Releasing that gives back a string, not an object, and the read model then fails to
    /// materialize. Pushing the metadata down to every leaf keeps encryption symmetric with the release walk,
    /// keeps each value independently encrypted, and preserves the document shape.
    /// <para>
    /// An array-typed node is deliberately left as a container: coarse metadata on a whole collection is an
    /// established, separately handled behavior (the collection is blob-encrypted and its shape restored on
    /// release). Object members reached *through* an array's item schema are still descended into.
    /// </para>
    /// </remarks>
    static void AddSchemaMetadata(JsonObject schema, SchemaMetadataCategory category, IEnumerable<(string MetadataType, string Details)> metadata, string property = "")
    {
        var metadataAsArray = metadata as IReadOnlyCollection<(string MetadataType, string Details)> ?? [.. metadata];

        if (schema["properties"] is JsonObject properties && properties.Count > 0)
        {
            foreach (var (propertyName, propertySchema) in properties.ToArray())
            {
                if (propertySchema is JsonObject propertySchemaObject)
                {
                    AddSchemaMetadata(propertySchemaObject, category, metadataAsArray, propertyName);
                }
            }

            return;
        }

        AddLeafMetadata(schema, category, metadataAsArray, property);
    }

    static void AddLeafMetadata(JsonObject schema, SchemaMetadataCategory category, IEnumerable<(string MetadataType, string Details)> metadata, string property)
    {
        var key = MetadataKeyFor(category);
        if (!schema.ContainsKey(key))
        {
            schema[key] = new JsonArray();
        }

        var metadataArr = schema[key]!.AsArray();
        foreach (var item in metadata)
        {
            // A container handler stops the kernel's walk, so it must agree with item protection too.
            foreach (var (node, name) in ProtectionNodes(schema, property))
            {
                ValidateProtection(node, category, item.MetadataType, name);
            }

            // Keep matching concept protection on the items, including its original details.
            if (HasMetadata(schema, key, item.MetadataType) || HasMetadata(schema["items"] as JsonObject, key, item.MetadataType)) continue;

            metadataArr.Add(JsonSerializer.SerializeToNode(
                new ComplianceSchemaMetadata(item.MetadataType, item.Details)));
        }

        if (metadataArr.Count == 0) schema.Remove(key);
    }

    static string MetadataKeyFor(SchemaMetadataCategory category) =>
        category == SchemaMetadataCategory.Compliance ? ComplianceJsonSchemaExtensions.ComplianceKey : SecurityJsonSchemaExtensions.SecurityKey;

    static EncryptionScope? EncryptionScopeFor(string? metadataType) => metadataType switch
    {
        "EncryptedSubject" => EncryptionScope.Subject,
        "EncryptedNamespace" => EncryptionScope.Namespace,
        "EncryptedGlobal" => EncryptionScope.Global,
        _ => null
    };

    static IEnumerable<(JsonObject Schema, string Property)> ProtectionNodes(JsonObject schema, string property)
    {
        yield return (schema, property);
        foreach (var (child, name) in ProtectionChildren(schema, property))
        {
            foreach (var node in ProtectionNodes(child, name)) yield return node;
        }
    }

    static IEnumerable<(JsonObject Schema, string Property)> ProtectionChildren(JsonObject schema, string property)
    {
        if (schema["items"] is JsonObject items) yield return (items, property);
        if (schema["properties"] is not JsonObject properties) yield break;
        foreach (var (name, child) in properties)
        {
            if (child is JsonObject childSchema) yield return (childSchema, name);
        }
    }

    static void ValidateProtection(JsonObject schema, SchemaMetadataCategory category, string metadataType, string property)
    {
        var security = schema[SecurityJsonSchemaExtensions.SecurityKey] as JsonArray ?? [];
        var scopes = security.OfType<JsonObject>()
            .Select(entry => EncryptionScopeFor(entry[nameof(ComplianceSchemaMetadata.metadataType)]?.GetValue<string>()))
            .Append(category == SchemaMetadataCategory.Security ? EncryptionScopeFor(metadataType) : null)
            .OfType<EncryptionScope>().Distinct().ToArray();
        if (scopes.Length == 0) return;

        var addingPII = category == SchemaMetadataCategory.Compliance && metadataType == ComplianceMetadataType.PII.Value;
        if (addingPII || HasMetadata(schema, ComplianceJsonSchemaExtensions.ComplianceKey, ComplianceMetadataType.PII.Value))
        {
            throw new PIIAndEncryptedCombinedNotSupported(property);
        }

        if (scopes.Length > 1)
        {
            throw new ConflictingEncryptionScopes(property, scopes[0], scopes[1]);
        }
    }

    static bool HasMetadata(JsonObject? schema, string key, string metadataType) =>
        schema?[key] is JsonArray metadata && HasMetadataOfType(metadata, metadataType);

    /// <summary>
    /// Checks whether a schema metadata array already carries metadata of a given type.
    /// </summary>
    /// <param name="metadataArray">The schema metadata array to check.</param>
    /// <param name="metadataType">The metadata type to look for.</param>
    /// <returns>True when the metadata type is already present, false if not.</returns>
    /// <remarks>
    /// A leaf can be reached by more than one marker — for example a <c language="csharp">[PII]</c> concept inside a value object
    /// whose type is itself marked <c language="csharp">[PII]</c>. Recording the same metadata type twice adds nothing and makes
    /// the generated schema noisier to read and to diff.
    /// </remarks>
    static bool HasMetadataOfType(JsonArray metadataArray, string metadataType) =>
        metadataArray
            .OfType<JsonObject>()
            .Any(_ => _[nameof(ComplianceSchemaMetadata.metadataType)]?.GetValue<string>() == metadataType);

    static bool IsAnnotatedNullable(ICustomAttributeProvider? attributeProvider)
    {
        var nullabilityCtx = new NullabilityInfoContext();
        switch (attributeProvider)
        {
            case ParameterInfo paramInfo:
                var paramNullability = nullabilityCtx.Create(paramInfo);
                return paramNullability.ReadState == NullabilityState.Nullable ||
                       paramNullability.WriteState == NullabilityState.Nullable;
            case PropertyInfo propInfo:
                var propNullability = nullabilityCtx.Create(propInfo);
                return propNullability.ReadState == NullabilityState.Nullable ||
                       propNullability.WriteState == NullabilityState.Nullable;
            default:
                return false;
        }
    }

    static bool PropertyIsNullable(Type type, ICustomAttributeProvider? attributeProvider) =>
        Nullable.GetUnderlyingType(type) is not null || IsAnnotatedNullable(attributeProvider);

    static bool HasOnlyDefaultValue(JsonObject propertySchema) =>
        propertySchema.Count == 1 && propertySchema.ContainsKey("default");

    static void ThrowIfSelfReferencing(Type type, Type representedAs)
    {
        if (representedAs == type)
        {
            throw new SelfReferencingJsonSchemaType(type);
        }
    }

    static void ThrowIfConflictingEncryptionScopes(PropertyInfo property)
    {
        if (property.PropertyType.GetCustomAttribute<EncryptedAttribute>() is not { } typeEncryption) return;

        var parameter = property.DeclaringType?.GetConstructors().MaxBy(_ => _.GetParameters().Length)?
            .GetParameters().FirstOrDefault(_ => string.Equals(_.Name, property.Name, StringComparison.OrdinalIgnoreCase));
        var propertyEncryption = property.GetCustomAttribute<EncryptedAttribute>() ??
            property.DeclaringType?.GetCustomAttribute<EncryptedAttribute>() ??
            parameter?.GetCustomAttribute<EncryptedAttribute>();
        if (propertyEncryption is not null && propertyEncryption.Scope != typeEncryption.Scope)
        {
            throw new ConflictingEncryptionScopes(property.Name, typeEncryption.Scope, propertyEncryption.Scope);
        }
    }

    static Type? GetUnwrappedEnumerableElementType(Type type)
    {
        var elementType = type.GetEnumerableElementType();
        return elementType is null ? null : Nullable.GetUnderlyingType(elementType) ?? elementType;
    }

    static void MarkEventPropertiesRequiringJsonPresence(JsonTypeInfo typeInfo, JsonObject schema, bool isReadModel)
    {
        if (isReadModel || schema["properties"] is not JsonObject properties) return;

        foreach (var property in typeInfo.Properties)
        {
            if (property.IsRequired && properties[property.Name] is JsonObject declaration)
            {
                declaration["$comment"] = JsonSchemaAnnotations.JsonRequiredComment;
            }
        }
    }

    JsonNode TransformReadModelNode(JsonSchemaExporterContext context, JsonNode schema)
    {
        RestoreConceptDictionaryValueSchema(context.TypeInfo.Type, context.PropertyInfo?.AttributeProvider, schema);
        var transformed = TransformNode(context, schema, restorePropertiesWithDefaultValues: true, preserveUnformattedNullability: true);
        var attributes = context.PropertyInfo?.AttributeProvider?.GetCustomAttributes(true) ?? [];
        var lengths = attributes.Select(attribute => attribute switch
        {
            System.ComponentModel.DataAnnotations.MaxLengthAttribute length when length.Length > 0 => (int?)length.Length,
            System.ComponentModel.DataAnnotations.StringLengthAttribute length => length.MaximumLength,
            System.ComponentModel.DataAnnotations.LengthAttribute length => length.MaximumLength,
            _ => null
        }).Where(length => length is not null).ToArray();
        if (transformed is JsonObject node && lengths.Length > 0)
        {
            node["maxLength"] = lengths.Min();
        }
        return transformed;
    }

    JsonNode TransformNode(JsonSchemaExporterContext context, JsonNode schema, bool restorePropertiesWithDefaultValues, Action<JsonObject, Type>? recordCompensation = null, bool preserveUnformattedNullability = false)
    {
        var type = context.TypeInfo.Type;
        var formatType = Nullable.GetUnderlyingType(type) ?? type;

        if (RepresentConverterBackedType(type, context.PropertyInfo?.AttributeProvider, recordCompensation, preserveUnformattedNullability) is { } represented)
        {
            return represented;
        }

        if (schema is not JsonObject schemaObj) return schema;

        // .NET 11 adds these annotations: deprecated for obsolete types and properties, and
        // contentEncoding for byte arrays. Keep the .NET 10 shape for precise and legacy events
        // (including older kernels) and read models.
        schemaObj.Remove("deprecated");
        schemaObj.Remove("contentEncoding");

        // Polymorphic base types (those that have registered derived types via [DerivedType]) are
        // stored verbatim. System.Text.Json's schema exporter only describes the abstract base's
        // own properties, which would make the schema-driven storage conversion strip the derived
        // type discriminator (_derivedTypeId) together with every concrete subtype property. Emitting
        // an open object schema (no fixed properties) makes the ExpandoObject converter preserve the
        // full polymorphic payload so the discriminator and concrete properties round-trip intact.
        if (!schemaObj.ContainsKey("$ref") && _derivedTypes.HasDerivatives(formatType))
        {
            schemaObj.Remove("properties");
            schemaObj.Remove("required");
            schemaObj.Remove("allOf");
            schemaObj.Remove("anyOf");
            schemaObj.Remove("oneOf");
            schemaObj.Remove("additionalProperties");
            schemaObj["type"] = "object";
            return schemaObj;
        }

        AddLeafTypeShape(schemaObj, formatType);
        AddKnownTypeFormat(schemaObj, type, context.PropertyInfo?.AttributeProvider);
        AddTypeMetadata(schemaObj, type);
        AddPropertyMetadata(schemaObj, context.PropertyInfo?.AttributeProvider);

        // Preserve the CLR name on nested object schemas too. Composite Ids are emitted inline by the
        // serializer, so declaration generation needs the title to recover the key type from the Id schema.
        if (context.TypeInfo.Kind == JsonTypeInfoKind.Object)
        {
            if (restorePropertiesWithDefaultValues)
            {
                PreserveConstructorParameterDefaults(context.TypeInfo, schemaObj, recordCompensation, preserveUnformattedNullability);
                MarkEventPropertiesRequiringJsonPresence(context.TypeInfo, schemaObj, isReadModel: preserveUnformattedNullability);
            }

            AddObjectTitle(context, schemaObj, formatType);
        }

        // Compensation metadata only applies to the top-level type schema.
        if (context.PropertyInfo is null)
        {
            AddCompensationMetadata(schemaObj, type, recordCompensation);
        }

        return schema;
    }

    void AddLeafTypeShape(JsonObject schemaObj, Type formatType)
    {
        // Geospatial types serialize as GeoJSON via their own converters and are materialized as the
        // typed CLR value by the schema-aware ExpandoObject converters using the format metadata
        // (set from the registered type formats in the "known types" block below). Emit a leaf schema
        // carrying only that format so the value is treated as a single typed value and not flattened
        // into sub-properties (which would drop the coordinates and surface as a JsonElement).
        if (formatType == typeof(Point) || formatType == typeof(LineString) || formatType == typeof(Polygon))
        {
            schemaObj.Remove("properties");
            schemaObj.Remove("required");
            schemaObj["type"] = "object";
        }

        // For enum types, embed the integer values and string names so that converters can
        // detect enum fields and map between integer BSON values and string enum names.
        if (formatType.IsEnum)
        {
            var enumValues = Enum.GetValuesAsUnderlyingType(formatType).Cast<int>().ToArray();
            var enumNames = Enum.GetNames(formatType);
            schemaObj["enum"] = new JsonArray([.. enumValues.Select(v => (JsonNode?)JsonValue.Create(v))]);
            schemaObj["x-enumNames"] = new JsonArray([.. enumNames.Select(n => (JsonNode?)JsonValue.Create(n))]);
        }
    }

    void AddKnownTypeFormat(JsonObject schemaObj, Type type, ICustomAttributeProvider? attributeProvider)
    {
        var formatType = Nullable.GetUnderlyingType(type) ?? type;
        if (_typeFormats.IsKnown(formatType))
        {
            var format = _typeFormats.GetFormatForType(formatType);

            // Preserve the nullable marker for known value types (e.g. DateTimeOffset?, int?). STJ's
            // JsonSchemaExporter does not carry the Nullable<T>/NRT marker into the format, so a nullable
            // scalar would otherwise share its non-nullable form's format — making IsNullable() false and
            // GetDefaultValue() synthesize a type-default sentinel (e.g. 0001-01-01 for DateTimeOffset) for an
            // unset optional at read time. Appending '?' makes IsNullable() return true so the value
            // materializes as null/absent instead. Symmetric with the nullable-concept handling above.
            if (PropertyIsNullable(type, attributeProvider) && !format.EndsWith('?'))
            {
                format += "?";
            }

            schemaObj["format"] = format;
        }
    }

    void AddObjectTitle(JsonSchemaExporterContext context, JsonObject schema, Type formatType)
    {
        if (context.PropertyInfo is null || schema["properties"] is JsonObject)
        {
            schema["title"] = context.PropertyInfo is null ? context.TypeInfo.Type.Name : formatType.Name;
        }
        else if (schema["oneOf"] is JsonArray alternatives)
        {
            foreach (var alternative in alternatives.OfType<JsonObject>().Where(_ => _["properties"] is JsonObject))
            {
                alternative["title"] = formatType.Name;
            }
        }
    }

    void AddCompensationMetadata(JsonObject schema, Type type, Action<JsonObject, Type>? recordCompensation)
    {
        var compensationAttribute = type.GetCustomAttribute<CompensationForAttribute>();
        if (compensationAttribute is null) return;

        if (recordCompensation is not null)
        {
            recordCompensation(schema, compensationAttribute.CompensatedEventType);
        }
        else
        {
            var compensatedEventType = compensationAttribute.CompensatedEventType.GetEventType();
            schema[CompensationJsonSchemaExtensions.CompensationForKey] = compensatedEventType.Id.Value;
        }
    }

    void AddTypeMetadata(JsonObject schema, Type type)
    {
        if (_metadataResolver.HasMetadataFor(type))
        {
            AddComplianceMetadata(schema, _metadataResolver.GetMetadataFor(type));
        }

        if (_securityMetadataResolver.HasMetadataFor(type))
        {
            AddSecurityMetadata(schema, _securityMetadataResolver.GetMetadataFor(type));
        }
    }

    void AddPropertyMetadata(JsonObject schema, ICustomAttributeProvider? attributeProvider)
    {
        var property = attributeProvider as PropertyInfo;
        if (attributeProvider is ParameterInfo parameter)
        {
            property = parameter.Member.DeclaringType?.GetProperty(
                parameter.Name ?? string.Empty,
                BindingFlags.Public | BindingFlags.Instance);
        }

        if (property is null) return;

        // The resolver prefers type attributes over constructor parameters, so both scopes may not reach the merge.
        ThrowIfConflictingEncryptionScopes(property);

        if (_metadataResolver.HasMetadataFor(property))
        {
            AddComplianceMetadata(schema, _metadataResolver.GetMetadataFor(property), property.Name);
        }

        if (_securityMetadataResolver.HasMetadataFor(property))
        {
            AddSecurityMetadata(schema, _securityMetadataResolver.GetMetadataFor(property), property.Name);
        }
    }

    /// <summary>
    /// Preserves constructor parameter defaults alongside the property schema.
    /// </summary>
    /// <param name="typeInfo">The <see cref="JsonTypeInfo"/> of the object whose properties to restore.</param>
    /// <param name="schema">The object's schema node.</param>
    /// <param name="recordCompensation">Optional unresolved structural compensation recorder.</param>
    /// <param name="preserveUnformattedNullability">Whether read-model nullability should be preserved for unformatted representations.</param>
    /// <remarks>
    /// System.Text.Json's schema exporter describes a property served by a custom converter - a concept, for instance -
    /// with an empty schema that the node transform replaces. When the property's constructor parameter has a default value
    /// (<c language="csharp">OwnerSubject? Owner = null</c>), the exporter's schema for it carries only the default and does not pass
    /// through the node transform with the property's type. The property ends up as <c language="csharp">{"default": null}</c> - no type, no format and no compliance metadata - so the
    /// value is dropped when the read model is read and a <c language="csharp">[PII]</c> value is stored in the clear. The object's own
    /// transform still sees the property, so the schema is produced here the same way it would be without the default,
    /// and the default is kept.
    /// </remarks>
    void PreserveConstructorParameterDefaults(JsonTypeInfo typeInfo, JsonObject schema, Action<JsonObject, Type>? recordCompensation, bool preserveUnformattedNullability)
    {
        if (schema["properties"] is not JsonObject properties) return;

        foreach (var property in typeInfo.Properties)
        {
            if (property.AssociatedParameter is not { HasDefaultValue: true } parameter || properties[property.Name] is not JsonObject propertySchema) continue;

            if (!propertySchema.ContainsKey("default"))
            {
                propertySchema["default"] = JsonSerializer.SerializeToNode(parameter.DefaultValue, parameter.ParameterType, _serializerOptions);
            }

            if (HasOnlyDefaultValue(propertySchema) &&
                RepresentConverterBackedType(property.PropertyType, property.AttributeProvider, recordCompensation, preserveUnformattedNullability) is JsonObject restored)
            {
                restored["default"] = propertySchema["default"]?.DeepClone();
                properties[property.Name] = restored;
            }
        }
    }

    /// <summary>
    /// Produces the schema for a type whose own <see cref="System.Text.Json.Serialization.JsonConverter"/> decides what goes on the wire.
    /// </summary>
    /// <param name="type">The declared <see cref="Type"/>.</param>
    /// <param name="attributeProvider">The property or parameter the type is declared on, if any.</param>
    /// <param name="recordCompensation">Optional unresolved structural compensation recorder.</param>
    /// <param name="preserveUnformattedNullability">Whether read-model nullability should be preserved for unformatted representations.</param>
    /// <returns>The schema node, or null when the type is not converter backed and its exported schema stands.</returns>
    JsonNode? RepresentConverterBackedType(Type type, ICustomAttributeProvider? attributeProvider, Action<JsonObject, Type>? recordCompensation, bool preserveUnformattedNullability)
    {
        var formatType = Nullable.GetUnderlyingType(type) ?? type;

        // An explicit [JsonSchemaType] declaration states what a type's own JsonConverter actually produces.
        // System.Text.Json's schema exporter cannot introspect a custom converter, so without this the schema
        // describes the CLR shape while the wire carries something else entirely — and the value stops
        // round-tripping through the sink. It is resolved before the concept branch so an explicit declaration
        // always wins over an inferred representation, and after the Nullable<> unwrap so that a nullable
        // value type is recognized as its adorned underlying type.
        if (formatType.GetCustomAttribute<JsonSchemaTypeAttribute>() is { } jsonSchemaType)
        {
            ThrowIfSelfReferencing(formatType, jsonSchemaType.Type);
            return RepresentAs(jsonSchemaType.Type, type, attributeProvider, recordCompensation, preserveUnformattedNullability);
        }

        // Handle concept types - redirect to the underlying primitive type's schema
        if (type.IsConcept())
        {
            return RepresentAs(type.GetConceptValueType(), type, attributeProvider, recordCompensation, preserveUnformattedNullability);
        }

        // Handle enumerables whose element type is a concept (e.g. IReadOnlyList<Requirement>).
        // System.Text.Json's schema exporter cannot introspect the EnumerableConceptAsJsonConverter,
        // so it emits a permissive boolean schema (`true`) for the property. A non-object schema is
        // not a JsonObject, so it is excluded from the read model's flattened properties — which
        // silently drops the property from the persisted document (it never reaches the storage sink).
        // Emit a proper array schema whose items are the concept's underlying primitive schema, the
        // same primitive mapping a scalar concept gets, so the value round-trips through the sink.
        if (type != typeof(string) && type.IsEnumerable() && !type.IsDictionary())
        {
            var elementType = GetUnwrappedEnumerableElementType(type);
            if (elementType?.IsConcept() == true)
            {
                return RepresentConceptCollection(elementType, attributeProvider, recordCompensation, preserveUnformattedNullability);
            }
        }

        return null;
    }

    JsonObject RepresentConceptCollection(Type elementType, ICustomAttributeProvider? attributeProvider, Action<JsonObject, Type>? recordCompensation, bool preserveUnformattedNullability)
    {
        var underlyingItemType = elementType.GetConceptValueType();
        var itemSchema = _serializerOptions.GetJsonSchemaAsNode(underlyingItemType, StructuralOptionsFor(recordCompensation, preserveUnformattedNullability));

        // The element concept's own schema metadata has to be carried onto the item schema. This
        // branch bypasses the scalar-concept path, so without it a [PII] or [Encrypted] concept
        // loses its classification the moment it is put in a list — and a value that is encrypted as a
        // scalar would be persisted in the clear as a list element.
        if (itemSchema is JsonObject itemSchemaObject)
        {
            AddTypeMetadata(itemSchemaObject, elementType);
        }

        var arraySchema = new JsonObject
        {
            ["type"] = "array",
            ["items"] = itemSchema
        };
        AddPropertyMetadata(arraySchema, attributeProvider);
        return arraySchema;
    }

    /// <summary>
    /// Produces the schema of a different type in place of the declared type's own schema.
    /// </summary>
    /// <param name="representedAs">The <see cref="Type"/> whose schema describes what actually goes on the wire.</param>
    /// <param name="declaredType">The declared <see cref="Type"/> being represented.</param>
    /// <param name="attributeProvider">The property or parameter the type is declared on, if any.</param>
    /// <param name="recordCompensation">Optional unresolved structural compensation recorder.</param>
    /// <param name="preserveUnformattedNullability">Whether read-model nullability should be preserved for unformatted representations.</param>
    /// <returns>The schema node for <paramref name="representedAs"/>, carrying the declared type's metadata.</returns>
    /// <remarks>
    /// The declared type's compliance metadata has to travel onto the substituted schema — the classification
    /// belongs to the value, not to the shape it happens to serialize as, and losing it here would persist a
    /// <c language="csharp">[PII]</c> value in the clear.
    /// <para>
    /// The nullable marker has to be re-applied for the same reason: System.Text.Json's schema exporter does not
    /// propagate NRT nullable markers through custom converters, so the actual property nullability is read via
    /// <see cref="NullabilityInfoContext"/>. When the property is nullable, '?' is appended to the format, or
    /// 'null' is included in the read-model schema type for unformatted representations, so that
    /// <c language="csharp">IsNullable()</c> returns true and <c language="csharp">GetDefaultValue()</c> returns null rather than the primitive
    /// default (e.g. 0 for ulong). Event schemas retain their unformatted type declarations so existing event
    /// generations remain compatible with their registered schemas.
    /// </para>
    /// </remarks>
    JsonNode RepresentAs(Type representedAs, Type declaredType, ICustomAttributeProvider? attributeProvider, Action<JsonObject, Type>? recordCompensation, bool preserveUnformattedNullability)
    {
        var representedSchema = _serializerOptions.GetJsonSchemaAsNode(representedAs, StructuralOptionsFor(recordCompensation, preserveUnformattedNullability));
        if (representedSchema is not JsonObject representedSchemaObject) return representedSchema;

        AddTypeMetadata(representedSchemaObject, declaredType);

        AddPropertyMetadata(representedSchemaObject, attributeProvider);

        if (PropertyIsNullable(declaredType, attributeProvider))
        {
            MakeSchemaNullable(representedSchemaObject, preserveUnformattedNullability);
        }

        return representedSchema;
    }
}
