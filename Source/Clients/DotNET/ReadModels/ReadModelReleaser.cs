// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using System.Text.Json;
using Cratis.Chronicle.Contracts;
using Cratis.Chronicle.Contracts.Compliance;
using Cratis.Chronicle.Schemas;
using Grpc.Core;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.ReadModels;

/// <summary>
/// Runs the release pass over read model instances - decrypting both compliance (<c language="csharp">[PII]</c>) and
/// security (<c language="csharp">[Encrypted]</c>) fields, via the kernel's generalized schema metadata handling.
/// </summary>
/// <param name="eventStore">The <see cref="IEventStore"/> the read models belong to.</param>
/// <param name="schemaGenerator">The <see cref="IJsonSchemaGenerator"/> for describing the payload.</param>
/// <param name="servicesAccessor">The <see cref="IChronicleServicesAccessor"/> for reaching the kernel.</param>
/// <param name="jsonSerializerOptions">The <see cref="JsonSerializerOptions"/> the payload round-trips through.</param>
/// <param name="logger">The <see cref="ILogger"/> for diagnostics.</param>
internal class ReadModelReleaser(
    IEventStore eventStore,
    IJsonSchemaGenerator schemaGenerator,
    IChronicleServicesAccessor servicesAccessor,
    JsonSerializerOptions jsonSerializerOptions,
    ILogger logger)
{
    const int MaxBatchItems = 100;
    const int MaxBatchBytes = 4 * 1024 * 1024;

    volatile bool _batchUnsupported;

    /// <summary>
    /// Release the compliance- and security-annotated values on a read model instance.
    /// </summary>
    /// <typeparam name="TReadModel">Type of read model to release.</typeparam>
    /// <param name="instance">The instance to release.</param>
    /// <returns>The released instance, or the original when there is nothing to release.</returns>
    public async Task<TReadModel> Release<TReadModel>(TReadModel instance)
    {
        if (instance is null)
        {
            return instance;
        }

        var schema = schemaGenerator.GenerateForReadModel(typeof(TReadModel));
        if (!schema.HasSchemaMetadata())
        {
            return instance;
        }

        return await ReleaseAgainst(schema, instance);
    }

    /// <summary>
    /// Release the compliance- and security-annotated values on a sequence of read model instances.
    /// </summary>
    /// <typeparam name="TReadModel">Type of read model to release.</typeparam>
    /// <param name="instances">The instances to release.</param>
    /// <returns>The released instances.</returns>
    /// <remarks>
    /// Whether a read model has anything to release is a property of its type, not of any one instance, so the schema
    /// is resolved and asked once for the whole sequence. The overwhelmingly common case - a read model that carries no
    /// schema metadata at all - then costs one lookup rather than one per instance, and the sequence is handed back
    /// untouched instead of being copied into a new list only to hold the same references.
    /// </remarks>
    public Task<IEnumerable<TReadModel>> Release<TReadModel>(IEnumerable<TReadModel> instances) => ReleaseWhereNeeded(instances);

    /// <summary>
    /// Deserialize the selected rows before handing them to the caller, releasing only those the kernel did not handle.
    /// </summary>
    /// <typeparam name="TReadModel">Type of read model to deserialize.</typeparam>
    /// <param name="instances">The raw instances.</param>
    /// <param name="releasedByKernel">The kernel's per-row status. Older kernels omit it.</param>
    /// <param name="skip">The number of leading rows to omit.</param>
    /// <param name="take">The maximum number of rows to return.</param>
    /// <returns>The selected, released instances.</returns>
    public async Task<IEnumerable<TReadModel>> DeserializeAndRelease<TReadModel>(
        IEnumerable<string> instances,
        IList<bool> releasedByKernel,
        int skip = 0,
        int take = int.MaxValue)
    {
        var rows = instances.Skip(skip).Take(take)
            .Select(json => JsonSerializer.Deserialize<TReadModel>(json, jsonSerializerOptions)!)
            .ToArray();
        return Enumerable.Range(0, rows.Length).All(WasReleased)
            ? rows
            : await ReleaseWhereNeeded(rows, WasReleased);

        bool WasReleased(int index) => skip + index < releasedByKernel.Count && releasedByKernel[skip + index];
    }

    static bool ShouldFlushBatch(int batchCount, int batchBytes, int payloadBytes) =>
        // Even a payload that exceeds the target byte budget gets its own batch.
        batchCount > 0 && (batchCount == MaxBatchItems || payloadBytes > MaxBatchBytes - batchBytes);

    Subject? GetSubjectForRelease<TReadModel>(JsonSchema schema, TReadModel instance, bool alreadyReleased) =>
        alreadyReleased || instance is null ? null : ResolveSubject(schema, instance);

    async Task<IEnumerable<TReadModel>> ReleaseWhereNeeded<TReadModel>(IEnumerable<TReadModel> instances, Func<int, bool>? wasReleased = null)
    {
        var schema = schemaGenerator.GenerateForReadModel(typeof(TReadModel));
        if (!schema.HasSchemaMetadata())
        {
            return instances;
        }

        var schemaJson = schema.ToJson();
        var result = new List<TReadModel>();
        var batch = new List<(int Index, ReleaseManyItem Item)>();
        var batchBytes = 0;
        foreach (var instance in instances)
        {
            var index = result.Count;
            result.Add(instance);
            var subject = GetSubjectForRelease(schema, instance, wasReleased?.Invoke(index) == true);
            if (subject is null)
            {
                continue;
            }

            var payload = JsonSerializer.Serialize(instance, jsonSerializerOptions);
            var payloadBytes = Encoding.UTF8.GetByteCount(payload);
            if (ShouldFlushBatch(batch.Count, batchBytes, payloadBytes))
            {
                await ReleaseBatch(schemaJson, batch, result);
                batch.Clear();
                batchBytes = 0;
            }

            batch.Add((index, new ReleaseManyItem { Subject = subject.Value, Payload = payload }));
            batchBytes += payloadBytes;
        }

        if (batch.Count > 0)
        {
            await ReleaseBatch(schemaJson, batch, result);
        }

        return result;
    }

    async Task<TReadModel> ReleaseAgainst<TReadModel>(JsonSchema schema, TReadModel instance)
    {
        var subject = ResolveSubject(schema, instance);
        if (subject is null)
        {
            return instance;
        }

        var payload = JsonSerializer.Serialize(instance, jsonSerializerOptions);
        var released = await ReleasePayload<TReadModel>(subject.Value, schema.ToJson(), payload);
        return ApplyRelease(instance, released);
    }

    /// <summary>
    /// Resolve the subject for an instance against a schema already known to carry schema metadata.
    /// </summary>
    /// <typeparam name="TReadModel">Type of read model to release.</typeparam>
    /// <param name="schema">The schema describing the instance.</param>
    /// <param name="instance">The instance to release.</param>
    /// <returns>The subject to release against, or <see langword="null"/> if release should be skipped.</returns>
    /// <remarks>
    /// A subject-scoped value - <c language="csharp">[PII]</c>, or <c language="csharp">[Encrypted]</c> with the default
    /// <c language="csharp">EncryptionScope.Subject</c> - is keyed by a resolved subject, so when no subject resolves
    /// there is nothing for it to have been encrypted under, and skipping the call is correct (this is also the
    /// shape of a computed <c language="csharp">[PII]</c> value that was never round-tripped through encryption at
    /// all). A namespace- or global-scoped <c language="csharp">[Encrypted]</c> value is keyed independently of any
    /// subject, so it needs releasing regardless - and the read model carrying only that kind of value ordinarily
    /// has no <c language="csharp">Id</c> or <c language="csharp">[Subject]</c> at all, since there is no per-document
    /// identity for it to be scoped by. <see cref="SecurityJsonSchemaExtensions.HasSubjectIndependentSecurityMetadata"/>
    /// is what tells those two cases apart: only when the schema carries subject-independent security metadata does a
    /// failed subject resolution still fall back to <see cref="Subject.NotSet"/> rather than skip. The kernel already
    /// degrades a subject-scoped property it cannot resolve a key for to an empty value rather than failing the whole
    /// release (see <c language="csharp">JsonSchemaMetadataManager</c>), so <see cref="Subject.NotSet"/> is safe there
    /// even when the schema also carries subject-scoped metadata the instance genuinely has no subject for.
    /// </remarks>
    Subject? ResolveSubject<TReadModel>(JsonSchema schema, TReadModel instance)
    {
        var subject = ReadModelSubjectResolver.ResolveFrom(instance);
        if (subject is null)
        {
            if (!schema.HasSubjectIndependentSecurityMetadata())
            {
                if (SubjectScopedValuePresence.HasValue(schema, instance, jsonSerializerOptions))
                {
                    logger.NoSubjectForRelease(typeof(TReadModel).Name);
                }

                return null;
            }

            logger.NoResolvableSubjectFallingBackToNotSet(typeof(TReadModel).Name);
            subject = Subject.NotSet;
        }

        return subject;
    }

    async Task ReleaseBatch<TReadModel>(string schemaJson, List<(int Index, ReleaseManyItem Item)> batch, List<TReadModel> result)
    {
        if (await TryReleaseBatch(schemaJson, batch, result))
        {
            return;
        }

        foreach (var (index, item) in batch)
        {
            var released = await ReleasePayload<TReadModel>(item.Subject, schemaJson, item.Payload);
            result[index] = ApplyRelease(result[index], released);
        }
    }

    async Task<bool> TryReleaseBatch<TReadModel>(string schemaJson, List<(int Index, ReleaseManyItem Item)> batch, List<TReadModel> result)
    {
        if (_batchUnsupported)
        {
            return false;
        }

        ReleaseManyResponse response;
        try
        {
            response = await servicesAccessor.Services.Compliance.ReleaseMany(new ReleaseManyRequest
            {
                EventStore = eventStore.Name,
                Namespace = eventStore.Namespace,
                Schema = schemaJson,
                Items = batch.Select(entry => entry.Item).ToArray()
            });
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.Unimplemented)
        {
            _batchUnsupported = true;
            return false;
        }

        if (response.Results.Count != batch.Count)
        {
            throw new InvalidOperationException("The compliance batch result count does not match the request item count.");
        }

        for (var i = 0; i < batch.Count; i++)
        {
            var (index, item) = batch[i];
            var released = ReleasedPayload<TReadModel>(item.Subject, response.Results[i]);
            result[index] = ApplyRelease(result[index], released);
        }

        return true;
    }

    TReadModel ApplyRelease<TReadModel>(TReadModel instance, string? released) => released is null
        ? instance
        : JsonSerializer.Deserialize<TReadModel>(released, jsonSerializerOptions) ?? instance;

    async Task<string?> ReleasePayload<TReadModel>(string subject, string schemaJson, string payload)
    {
        var response = await servicesAccessor.Services.Compliance.Release(new ReleaseRequest
        {
            EventStore = eventStore.Name,
            Namespace = eventStore.Namespace,
            Subject = subject,
            Schema = schemaJson,
            Payload = payload
        });

        return ReleasedPayload<TReadModel>(subject, response);
    }

    string? ReleasedPayload<TReadModel>(string subject, ReleaseResponse response)
    {
        if (!response.HasError)
        {
            return response.Payload;
        }

        logger.FailedToRelease(typeof(TReadModel).Name, subject, response.Error);
        return null;
    }
}
