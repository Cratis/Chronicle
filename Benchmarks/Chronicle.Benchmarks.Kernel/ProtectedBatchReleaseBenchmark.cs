// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Toolchains.InProcess.Emit;
using Cratis.Chronicle.Compliance;
using Cratis.Chronicle.Compliance.GDPR;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventTypes;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.ProtectedValues;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.Compliance;
using Cratis.Types;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Benchmarks.Kernel;

/// <summary>Measures releasing one batch of events that each belong to a different person, with a simulated latency on every authoritative erasure read.</summary>
[MemoryDiagnoser]
[Config(typeof(BenchmarkConfiguration))]
public class ProtectedBatchReleaseBenchmark
{
    static readonly EventType _eventType = new("person", 1);

    EventCompliance _compliance = null!;
    AppendedEvent[] _events = null!;
    Dictionary<EventType, EventTypeSchema> _schemas = null!;

    /// <summary>Gets or sets the number of people in the batch.</summary>
    [Params(1, 200)]
    public int People { get; set; }

    /// <summary>Gets or sets the simulated latency of one erasure read. Zero leaves only the work outside the reads.</summary>
    [Params(0, 2)]
    public int ReadMilliseconds { get; set; }

    /// <summary>Build the batch and warm the key cache, so that only the erasure reads reach the store.</summary>
    [GlobalSetup]
    public void Setup() => Initialize().GetAwaiter().GetResult();

    /// <summary>Release the batch.</summary>
    /// <returns>The released events.</returns>
    [Benchmark]
    public Task<AppendedEvent[]> ReleaseBatch() => _compliance.ReleaseStrict(_events, _schemas);

    async Task Initialize()
    {
        var keys = new CacheEncryptionKeyStorage(new KeyStorageWithSlowErasureReads(TimeSpan.FromMilliseconds(ReadMilliseconds)), TimeProvider.System);
        var encryption = new Encryption();
        var converter = new ExpandoObjectConverter(new TypeFormats());
        var manager = new JsonSchemaMetadataManager(
            new KnownInstancesOf<IJsonSchemaMetadataValueHandler>(new PIICompliancePropertyValueHandler(new ManagedEncryptionKeyProvisioner(keys, encryption), keys, encryption)),
            NullLogger<JsonSchemaMetadataManager>.Instance);
        var schema = await JsonSchema.FromJsonAsync("""{"type":"object","properties":{"name":{"type":"string","compliance":[{"metadataType":"PII","details":""}]}}}""");
        _schemas = new() { [_eventType] = new(_eventType, EventTypeOwner.Client, EventTypeSource.Code, schema) };
        _compliance = new(manager, converter, new OwnSchemaCache());
        _events = new AppendedEvent[People];
        for (var index = 0; index < People; index++)
        {
            var subject = $"person-{index}";
            var content = await manager.Apply("store", "ns", schema, subject, new JsonObject { ["name"] = "protected-value" });
            var context = EventContext.Empty with { EventStore = "store", Namespace = "ns", Subject = subject, EventType = _eventType };
            _events[index] = new(context, converter.ToExpandoObject(content, schema));
        }

        var released = await ReleaseBatch();
        if (released.Any(@event => converter.ToJsonObject(@event.Content, schema)["name"]!.GetValue<string>() != "protected-value")) throw new InvalidOperationException("Benchmark must release every protected value.");
    }

    sealed class KeyStorageWithSlowErasureReads(TimeSpan latency) : InMemoryEncryptionKeyStorage, IEncryptionKeyStorage
    {
        async Task<EncryptionKeyErasure?> IEncryptionKeyStorage.GetErasureForRelease(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, EncryptionKeyIdentifier identifier)
        {
            if (latency > TimeSpan.Zero) await Task.Delay(latency);
            return await GetErasureFor(eventStore, eventStoreNamespace, identifier);
        }
    }

    sealed class OwnSchemaCache : IEventTypeSchemaCache
    {
        public ValueTask<JsonSchema> GetProtectionSchemaFor(EventStoreName eventStore, EventTypeId eventTypeId, EventTypeGeneration generation, JsonSchema ownSchema) => new(ownSchema);

        public string GetSchemaJsonFor(EventStoreName eventStore, EventTypeId eventTypeId, EventTypeGeneration generation) => throw new NotSupportedException();
    }

    sealed class BenchmarkConfiguration : ManualConfig
    {
        public BenchmarkConfiguration() => AddJob(Job.ShortRun.WithToolchain(InProcessEmitToolchain.Default));
    }
}
