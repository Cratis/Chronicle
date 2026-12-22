// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts;

namespace Cratis.Chronicle.Schemas;

/// <summary>
/// Defines a Json serializer that is schema-metadata aware - applying and releasing whatever a schema's
/// registered <see cref="IJsonSchemaMetadataValueHandler"/> instances say a value needs, regardless of which
/// <see cref="SchemaMetadataCategory"/> that value belongs to.
/// </summary>
/// <remarks>
/// This is the single, generalized engine both compliance (<c language="csharp">[PII]</c>) and security
/// (<c language="csharp">[Encrypted]</c>) values go through. Each registered handler reports its own
/// <see cref="SchemaMetadataCategory"/>, and this manager reads the matching
/// category's schema key for it. See <see cref="SchemaMetadataCategory"/> for why the categories are kept apart
/// at all.
/// </remarks>
public interface IJsonSchemaMetadataManager
{
    /// <summary>
    /// Applies protection while reporting the plaintext boundaries and exact keys used, ordered by ordinal path.
    /// </summary>
    /// <param name="eventStore">The event store.</param>
    /// <param name="eventStoreNamespace">The namespace.</param>
    /// <param name="schema">The content schema.</param>
    /// <param name="identifier">The subject identifier.</param>
    /// <param name="json">The plaintext document.</param>
    /// <returns>The protected document and its in-memory key uses.</returns>
    Task<(JsonObject Value, IReadOnlyList<ProtectedValueUse> Uses)> ApplyReportingKeys(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, JsonSchema schema, string identifier, JsonObject json);

    /// <summary>
    /// Locates protected boundaries without reading or provisioning keys, ordered by ordinal path.
    /// </summary>
    /// <param name="schema">The content schema.</param>
    /// <param name="identifier">The subject identifier.</param>
    /// <param name="json">The plaintext document.</param>
    /// <returns>The protected locations and detached plaintext values.</returns>
    /// <exception cref="ProtectedBoundaryUnsupported">A registered boundary cannot identify exactly one protection key.</exception>
    Task<IReadOnlyList<ProtectedValueLocation>> LocateProtectedValues(JsonSchema schema, string identifier, JsonObject json);

    /// <summary>
    /// Apply schema metadata rules to JSON.
    /// </summary>
    /// <param name="eventStore"><see cref="EventStoreName"/> the value belongs to.</param>
    /// <param name="eventStoreNamespace"><see cref="EventStoreNamespaceName"/> the value belongs to.</param>
    /// <param name="schema"><see cref="JsonSchema"/> that represents the object.</param>
    /// <param name="identifier">Identifier of the object.</param>
    /// <param name="json">JSON to apply rules for.</param>
    /// <returns>JSON with schema metadata rules applied.</returns>
    Task<JsonObject> Apply(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, JsonSchema schema, string identifier, JsonObject json);

    /// <summary>
    /// Apply schema metadata rules to a read model, storing erased PII as the marker returned by release.
    /// </summary>
    /// <param name="eventStore"><see cref="EventStoreName"/> the value belongs to.</param>
    /// <param name="eventStoreNamespace"><see cref="EventStoreNamespaceName"/> the value belongs to.</param>
    /// <param name="schema"><see cref="JsonSchema"/> that represents the object.</param>
    /// <param name="identifier">Identifier of the object.</param>
    /// <param name="json">JSON to apply rules for.</param>
    /// <returns>JSON with schema metadata rules applied.</returns>
    Task<JsonObject> ApplyToReadModel(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, JsonSchema schema, string identifier, JsonObject json) =>
        Apply(eventStore, eventStoreNamespace, schema, identifier, json);

    /// <summary>
    /// Release JSON from schema metadata rules.
    /// </summary>
    /// <param name="eventStore"><see cref="EventStoreName"/> the value belongs to.</param>
    /// <param name="eventStoreNamespace"><see cref="EventStoreNamespaceName"/> the value belongs to.</param>
    /// <param name="schema"><see cref="JsonSchema"/> that represents the object.</param>
    /// <param name="identifier">Identifier of the object.</param>
    /// <param name="json">JSON to release rules for.</param>
    /// <returns>Released version of the JSON.</returns>
    Task<JsonObject> Release(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, JsonSchema schema, string identifier, JsonObject json);

    /// <summary>
    /// Empty the already released values whose owner has been erased. Reads only; never creates a key.
    /// </summary>
    /// <param name="eventStore">The event store.</param>
    /// <param name="eventStoreNamespace">The namespace.</param>
    /// <param name="schema">The schema describing the content.</param>
    /// <param name="identifier">The identifier that owns the values.</param>
    /// <param name="json">The plain content.</param>
    /// <returns>The content with withheld values emptied.</returns>
    Task<JsonObject> WithholdErased(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, JsonSchema schema, string identifier, JsonObject json);

    /// <summary>
    /// Releases display content and reports confirmed erased paths in that content, not an erasure audit.
    /// </summary>
    /// <param name="eventStore">The event store.</param>
    /// <param name="eventStoreNamespace">The namespace.</param>
    /// <param name="schema">The content schema.</param>
    /// <param name="identifier">The subject identifier.</param>
    /// <param name="json">The protected content.</param>
    /// <returns>Released content and ordinally ordered erased paths using dotted members and bracketed indices.</returns>
    async Task<(JsonObject Value, IReadOnlyList<string> ErasedPaths)> ReleaseReportingErasedProperties(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, JsonSchema schema, string identifier, JsonObject json) =>
        (await Release(eventStore, eventStoreNamespace, schema, identifier, json), []);

    /// <summary>
    /// Release protected values for delivery outside the kernel, reporting the paths confirmed erased.
    /// </summary>
    /// <param name="eventStore">The <see cref="EventStoreName"/> the values are released for.</param>
    /// <param name="eventStoreNamespace">The <see cref="EventStoreNamespaceName"/> the values are released for.</param>
    /// <param name="schema">The <see cref="JsonSchema"/> describing the content.</param>
    /// <param name="identifier">The identifier the values were protected under.</param>
    /// <param name="json">The content to release.</param>
    /// <returns>The released content and the erased property paths.</returns>
    /// <remarks>Fails when the key store cannot answer, rather than releasing an empty value.</remarks>
    Task<(JsonObject Value, IReadOnlyList<string> ErasedPaths)> ReleaseReportingErasedPropertiesForDelivery(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, JsonSchema schema, string identifier, JsonObject json);

    /// <summary>
    /// Releases a document without substituting empty values for unavailable protected content.
    /// </summary>
    /// <param name="eventStore">The event store.</param>
    /// <param name="eventStoreNamespace">The namespace.</param>
    /// <param name="schema">The exact generation's schema.</param>
    /// <param name="identifier">The protection key identifier.</param>
    /// <param name="json">The complete stored document.</param>
    /// <returns>The fully released document, or null if any part cannot be released.</returns>
    Task<JsonObject?> TryRelease(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, JsonSchema schema, string identifier, JsonObject json) => Task.FromResult<JsonObject?>(null);

    /// <summary>
    /// Converts attempted content to its stored shape while keeping protected values opaque, as append does.
    /// </summary>
    /// <param name="schema">The generation schema.</param>
    /// <param name="json">The attempted plaintext.</param>
    /// <param name="convert">The loss-checked backend conversion.</param>
    /// <returns>The plaintext storage shape, or null if it cannot be established without loss.</returns>
    Task<JsonObject?> TryPrepareForComparison(JsonSchema schema, JsonObject json, Func<JsonObject, JsonObject?> convert) => Task.FromResult<JsonObject?>(null);

    /// <summary>
    /// Masks protected values before migration and restores them in every generation's storage shape.
    /// </summary>
    /// <param name="schema">The attempted generation schema.</param>
    /// <param name="json">The attempted plaintext.</param>
    /// <param name="convert">The loss-checked migration and backend conversion for each generation.</param>
    /// <param name="convertProtectedValue">Optional loss-checked conversion of a restored protected value for its target generation.</param>
    /// <returns>Complete plaintext generation content, or null if any generation cannot be prepared.</returns>
    Task<IReadOnlyDictionary<int, JsonObject>?> TryPrepareGenerationsForComparison(
        JsonSchema schema,
        JsonObject json,
        Func<JsonObject, Task<IReadOnlyDictionary<int, (JsonSchema Schema, JsonObject Content)>?>> convert,
        Func<int, JsonSchema, JsonNode, JsonNode?>? convertProtectedValue = null) => Task.FromResult<IReadOnlyDictionary<int, JsonObject>?>(null);

    /// <summary>
    /// Releases content with an explicit status per protected property path, retaining erased ciphertext.
    /// </summary>
    /// <param name="eventStore">The event store.</param>
    /// <param name="eventStoreNamespace">The event store namespace.</param>
    /// <param name="schema">The content schema.</param>
    /// <param name="identifier">The original subject identifier.</param>
    /// <param name="json">The protected content.</param>
    /// <returns>The released content and statuses keyed by property path.</returns>
    /// <exception cref="StrictSchemaMetadataReleaseNotSupported">The implementation cannot report release status.</exception>
    Task<StatusedRelease> ReleaseWithStatus(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, JsonSchema schema, string identifier, JsonObject json) =>
        throw new StrictSchemaMetadataReleaseNotSupported();

    /// <summary>
    /// Releases stored content for persistence, failing on operational errors rather than substituting erased values.
    /// </summary>
    /// <param name="eventStore">The event store.</param>
    /// <param name="eventStoreNamespace">The event store namespace.</param>
    /// <param name="schema">The content schema.</param>
    /// <param name="identifier">The original subject identifier.</param>
    /// <param name="json">The protected content.</param>
    /// <returns>Released content, including values confirmed erased.</returns>
    /// <exception cref="StrictSchemaMetadataReleaseNotSupported">The implementation does not support strict release.</exception>
    Task<JsonObject> ReleaseStrict(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, JsonSchema schema, string identifier, JsonObject json) =>
        throw new StrictSchemaMetadataReleaseNotSupported();
}
