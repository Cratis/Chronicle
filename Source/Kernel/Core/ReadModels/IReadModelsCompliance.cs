// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.ReadModels;

/// <summary>
/// Defines apply/release operations for read model instances - covering both compliance (<c language="csharp">[PII]</c>) and
/// security (<c language="csharp">[Encrypted]</c>) schema metadata alike, via the same generalized dispatch. A read model may
/// carry either, both, or neither; every method here handles whichever the schema actually declares.
/// </summary>
public interface IReadModelsCompliance
{
    /// <summary>
    /// Encrypts compliance- and security-annotated properties in a read model instance and writes the resolved subject.
    /// </summary>
    /// <param name="eventStore">The <see cref="EventStoreName"/> the read model belongs to.</param>
    /// <param name="eventStoreNamespace">The <see cref="EventStoreNamespaceName"/> the read model belongs to.</param>
    /// <param name="schema">The <see cref="JsonSchema"/> describing the read model's properties.</param>
    /// <param name="identifier">The subject identifier used as the encryption key reference.</param>
    /// <param name="instance">The <see cref="ExpandoObject"/> read model instance to encrypt.</param>
    /// <returns>A new <see cref="ExpandoObject"/> with the protected fields encrypted and the subject written.</returns>
    Task<ExpandoObject> Apply(
        EventStoreName eventStore,
        EventStoreNamespaceName eventStoreNamespace,
        JsonSchema schema,
        string identifier,
        ExpandoObject instance);

    /// <summary>
    /// Release (decrypt) compliance- and security-annotated properties in a read model <see cref="JsonObject"/> using the stored subject.
    /// </summary>
    /// <param name="eventStore">The <see cref="EventStoreName"/> the read model belongs to.</param>
    /// <param name="eventStoreNamespace">The <see cref="EventStoreNamespaceName"/> the read model belongs to.</param>
    /// <param name="schema">The <see cref="JsonSchema"/> describing the read model's properties.</param>
    /// <param name="instance">The <see cref="JsonObject"/> read model instance to decrypt.</param>
    /// <returns>The decrypted instance, or the original when release is not applicable.</returns>
    Task<JsonObject> ReleaseJson(
        EventStoreName eventStore,
        EventStoreNamespaceName eventStoreNamespace,
        JsonSchema schema,
        JsonObject instance);

    /// <summary>
    /// Release (decrypt) compliance- and security-annotated properties in a read model <see cref="JsonObject"/> whose
    /// subject lineage is supplied separately from the document.
    /// </summary>
    /// <param name="eventStore">The <see cref="EventStoreName"/> the read model belongs to.</param>
    /// <param name="eventStoreNamespace">The <see cref="EventStoreNamespaceName"/> the read model belongs to.</param>
    /// <param name="schema">The <see cref="JsonSchema"/> describing the read model's properties.</param>
    /// <param name="instance">The <see cref="JsonObject"/> read model instance to decrypt. Kernel bookkeeping is not read from it.</param>
    /// <param name="subject">The default compliance subject, or <see langword="null"/> when none is known.</param>
    /// <param name="subjects">The compliance subject of each top-level property that differs from <paramref name="subject"/>.</param>
    /// <returns>The decrypted instance, or the original when release is not applicable.</returns>
    Task<JsonObject> ReleaseJson(
        EventStoreName eventStore,
        EventStoreNamespaceName eventStoreNamespace,
        JsonSchema schema,
        JsonObject instance,
        string? subject,
        IReadOnlyDictionary<string, string> subjects);

    /// <summary>
    /// Release (decrypt) compliance- and security-annotated properties in a single read model instance.
    /// </summary>
    /// <param name="eventStore">The <see cref="EventStoreName"/> the read model belongs to.</param>
    /// <param name="eventStoreNamespace">The <see cref="EventStoreNamespaceName"/> the read model belongs to.</param>
    /// <param name="schema">The <see cref="JsonSchema"/> describing the read model's properties.</param>
    /// <param name="instance">The read model instance to decrypt.</param>
    /// <returns>The decrypted instance, or the original when release is not applicable.</returns>
    Task<ExpandoObject> Release(
        EventStoreName eventStore,
        EventStoreNamespaceName eventStoreNamespace,
        JsonSchema schema,
        ExpandoObject instance);

    /// <summary>
    /// Release (decrypt) compliance- and security-annotated properties in stored state that is written back afterwards.
    /// It equals <see cref="Release(EventStoreName, EventStoreNamespaceName, JsonSchema, ExpandoObject)"/>, except that it fails
    /// when the encryption key store cannot answer, rather than returning an empty value that would then be saved.
    /// </summary>
    /// <param name="eventStore">The <see cref="EventStoreName"/> the read model belongs to.</param>
    /// <param name="eventStoreNamespace">The <see cref="EventStoreNamespaceName"/> the read model belongs to.</param>
    /// <param name="schema">The <see cref="JsonSchema"/> describing the read model's properties.</param>
    /// <param name="instance">The read model instance to decrypt.</param>
    /// <returns>The decrypted instance, or the original when release is not applicable.</returns>
    Task<ExpandoObject> ReleaseForUpdate(
        EventStoreName eventStore,
        EventStoreNamespaceName eventStoreNamespace,
        JsonSchema schema,
        ExpandoObject instance);

    /// <summary>
    /// Release (decrypt) compliance- and security-annotated properties in a collection of read model instances.
    /// </summary>
    /// <param name="eventStore">The <see cref="EventStoreName"/> the read models belong to.</param>
    /// <param name="eventStoreNamespace">The <see cref="EventStoreNamespaceName"/> the read models belong to.</param>
    /// <param name="schema">The <see cref="JsonSchema"/> describing the read models' properties.</param>
    /// <param name="instances">The collection of instances to decrypt.</param>
    /// <returns>The decrypted instances.</returns>
    Task<IEnumerable<ExpandoObject>> Release(
        EventStoreName eventStore,
        EventStoreNamespaceName eventStoreNamespace,
        JsonSchema schema,
        IEnumerable<ExpandoObject> instances);

    /// <summary>
    /// Empty the values of a plain instance whose owner has been erased. Reads only; never creates a key.
    /// </summary>
    /// <param name="eventStore">The event store.</param>
    /// <param name="eventStoreNamespace">The namespace.</param>
    /// <param name="schema">The read model schema.</param>
    /// <param name="identifier">The owner when the instance names none.</param>
    /// <param name="instance">The plain instance.</param>
    /// <returns>The instance with withheld values emptied.</returns>
    Task<ExpandoObject> WithholdErased(
        EventStoreName eventStore,
        EventStoreNamespaceName eventStoreNamespace,
        JsonSchema schema,
        string identifier,
        ExpandoObject instance);
}
