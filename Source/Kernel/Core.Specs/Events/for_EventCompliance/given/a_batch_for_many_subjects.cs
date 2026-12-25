// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Compliance;
using Cratis.Chronicle.Compliance.GDPR;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.ProtectedValues;
using Cratis.Chronicle.ProtectedValues.for_ReleaseKeys.given;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.Compliance;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Events.for_EventCompliance.given;

public class a_batch_for_many_subjects : Specification
{
    protected const string PlainValue = "private-value";
    protected static readonly TimeSpan Grace = TimeSpan.FromSeconds(5);
    static readonly EventType _eventType = new("person", 1);

    protected readonly a_release_clock _clock = new();
    protected readonly ConcurrentDictionary<string, int> _reads = new();
    protected readonly ConcurrentDictionary<string, int> _keyLoads = new();
    protected Func<string, Task<EncryptionKeyErasure?>> _readFence = _ => Task.FromResult<EncryptionKeyErasure?>(null);
    protected readonly ConcurrentDictionary<string, int> _earlyKeyLoads = new();
    protected Func<string, Task<EncryptionKeyAtRevision?>> _loadLatestKey;
    protected Func<string, EncryptionKeyAtRevision?> _loadRecordedKey;
    protected Action<string> _onKeyRead = _ => { };
    protected EventCompliance _compliance;
    protected EncryptionKeyAtRevision _pair;

    readonly JsonSchema _schema = JsonSchema.FromJson("""{"type":"object","properties":{"name":{"type":"string","compliance":[{"metadataType":"PII","details":""}]}}}""");
    readonly ExpandoObjectConverter _converter = new(new TypeFormats());
    readonly Encryption _encryption = new();

    protected virtual bool KeepsLoadedKeys => true;

    void Establish()
    {
        _pair = new(_encryption.GenerateKey(), EncryptionKeyRevision.Initial);
        _loadLatestKey = _ => Task.FromResult<EncryptionKeyAtRevision?>(_pair);
        _loadRecordedKey = _ => _pair;
        var keys = Substitute.For<IEncryptionKeyStorage>();
        keys.GetErasureForRelease("store", "tenant", Arg.Any<EncryptionKeyIdentifier>()).Returns(call =>
        {
            var subject = call.Arg<EncryptionKeyIdentifier>().Value;
            _reads.AddOrUpdate(subject, 1, (_, count) => count + 1);
            return _readFence(subject);
        });
        keys.TryGetAtRevisionFor("store", "tenant", Arg.Any<EncryptionKeyIdentifier>(), Arg.Any<EncryptionKeyRevision>()).Returns(call =>
        {
            var subject = call.Arg<EncryptionKeyIdentifier>().Value;
            _keyLoads.AddOrUpdate(subject, 1, (_, count) => count + 1);
            _onKeyRead(subject);
            return _loadRecordedKey(subject);
        });
        keys.TryGetLatestFor("store", "tenant", Arg.Any<EncryptionKeyIdentifier>()).Returns(call =>
        {
            var subject = call.Arg<EncryptionKeyIdentifier>().Value;
            _earlyKeyLoads.AddOrUpdate(subject, 1, (_, count) => count + 1);
            _keyLoads.AddOrUpdate(subject, 1, (_, count) => count + 1);
            _onKeyRead(subject);
            return _loadLatestKey(subject);
        });
        var storage = KeepsLoadedKeys ? new CacheEncryptionKeyStorage(keys, _clock) : keys;
        var manager = new JsonSchemaMetadataManager(
            new KnownInstancesOf<IJsonSchemaMetadataValueHandler>(new PIICompliancePropertyValueHandler(new ManagedEncryptionKeyProvisioner(storage, _encryption), storage, _encryption)),
            NullLogger<JsonSchemaMetadataManager>.Instance);
        _compliance = new(manager, _converter, new OwnGenerationSchemaCache());
    }

    protected static string SubjectAt(int index) => $"subject-{index}";

    protected AppendedEvent[] Events(int count) => Enumerable.Range(0, count).Select(index => EventFor(index)).ToArray();

    protected AppendedEvent EventFor(int index, bool isProtected = true)
    {
        var value = JsonValue.Create(PlainValue);
        var content = new JsonObject { ["name"] = isProtected ? ProtectedValueCodec.Encrypt(_encryption, _pair.Key, value, _pair.Revision, new("store", "tenant", SubjectAt(index))) : value };
        var context = EventContext.Empty with { EventStore = "store", Namespace = "tenant", Subject = SubjectAt(index), EventType = _eventType };
        return new(context, _converter.ToExpandoObject(content, _schema));
    }

    protected AppendedEvent EventWithoutRecordedRevisionFor(int index)
    {
        var content = new JsonObject { ["name"] = ProtectedValueCodec.Encrypt(_encryption, _pair.Key, JsonValue.Create(PlainValue), _pair.Revision) };
        return EventFor(index) with { Content = _converter.ToExpandoObject(content, _schema) };
    }

    protected async Task<AppendedEvent[]> ReleaseReportingErasure(params AppendedEvent[] events)
    {
        using var scope = ReleaseKeys.BeginScope(_clock, Grace);
        return await _compliance.ReleaseReportingErasure(events, new Dictionary<EventType, EventTypeSchema> { [_eventType] = new(_eventType, EventTypeOwner.Client, EventTypeSource.Code, _schema) });
    }

    protected async Task<AppendedEvent[]> Release(params AppendedEvent[] events)
    {
        using var scope = ReleaseKeys.BeginScope(_clock, Grace);
        return await _compliance.ReleaseStrict(events, new Dictionary<EventType, EventTypeSchema> { [_eventType] = new(_eventType, EventTypeOwner.Client, EventTypeSource.Code, _schema) });
    }

    protected string NameIn(AppendedEvent @event) => _converter.ToJsonObject(@event.Content, _schema)["name"]!.GetValue<string>();
}
