// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.ProtectedValues;
using Cratis.Chronicle.ProtectedValues.for_ReleaseKeys.given;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.Compliance;

namespace Cratis.Chronicle.Events.for_EventCompliance;

public class when_erasure_arrives_during_strict_default_filling : a_key_store
{
    static readonly JsonSchema _schema = JsonSchema.FromJson("""
        {"type":"object","properties":{"name":{"type":"string","compliance":[{"metadataType":"PII","details":""}]}}}
        """);

    readonly a_release_clock _clock = new();
    AppendedEvent _stored;
    EventCompliance _compliance;
    Exception _error;
    bool _erased;

    void Establish()
    {
        _keys.GetErasureForRelease(EventStoreName.NotSet, EventStoreNamespaceName.NotSet, Identifier)
            .Returns(_ => _erased ? new EncryptionKeyErasure(_pair.Revision, [], false, 1) : null);
        var metadata = Substitute.For<IJsonSchemaMetadataManager>();
        metadata.ReleaseStrict(EventStoreName.NotSet, EventStoreNamespaceName.NotSet, _schema, Identifier, Arg.Any<JsonObject>())
            .Returns(async _ =>
            {
                await Release(_keys);
                return new JsonObject { ["name"] = "released" };
            });
        var defaults = Substitute.For<IEventContentDefaults>();
        defaults.Fill(Arg.Any<AppendedEvent>(), _schema).Returns(call =>
        {
            _erased = true;
            _clock.Advance(TimeSpan.FromSeconds(1));
            return call.Arg<AppendedEvent>();
        });
        var converter = new ExpandoObjectConverter(new TypeFormats());
        _stored = new(EventContext.Empty with { EventStore = EventStoreName.NotSet, Namespace = EventStoreNamespaceName.NotSet, Subject = Identifier },
            converter.ToExpandoObject(new JsonObject { ["name"] = "protected" }, _schema));
        _compliance = new(metadata, converter, new OwnGenerationSchemaCache(), defaults);
    }

    async Task Because()
    {
        using var scope = ReleaseKeys.BeginScope(_clock, TimeSpan.FromSeconds(1));
        _error = await Catch.Exception(() => _compliance.ReleaseStrict(_stored, _schema));
    }

    [Fact] void should_refuse_to_return_the_content() => _error.ShouldBeOfExactType<EncryptionKeyErased>();
}
