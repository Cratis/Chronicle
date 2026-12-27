// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Compliance;
using Cratis.Chronicle.Compliance.GDPR;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.ProtectedValues;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.Compliance;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.ReadModels.for_ReadModelsCompliance.when_round_tripping;

/// <summary>
/// Projections write typed values, such as a Guid, while earlier versions protected their quoted JSON text.
/// </summary>
public class and_formatted_values_are_protected : Specification
{
    const string Subject = "person-1";
    const string Note = "\"quoted by the person\"";

    static readonly Dictionary<string, object> _values = new()
    {
        ["reference"] = new Guid("6f0c1a52-3a3c-4c58-9d5e-0d6d1c0f7a11"),
        ["recordedAt"] = new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero),
        ["bornOn"] = new DateOnly(1990, 5, 6),
        ["wakesAt"] = new TimeOnly(6, 30, 15),
        ["slept"] = TimeSpan.FromMinutes(450),
        ["note"] = Note
    };

    readonly JsonSchema _schema = JsonSchema.FromJson(
        """
        {
          "type": "object",
          "properties": {
            "reference": { "type": "string", "format": "guid", "compliance": [{ "metadataType": "PII", "details": "" }] },
            "recordedAt": { "type": "string", "format": "date-time-offset", "compliance": [{ "metadataType": "PII", "details": "" }] },
            "bornOn": { "type": "string", "format": "date", "compliance": [{ "metadataType": "PII", "details": "" }] },
            "wakesAt": { "type": "string", "format": "time", "compliance": [{ "metadataType": "PII", "details": "" }] },
            "slept": { "type": "string", "format": "duration", "compliance": [{ "metadataType": "PII", "details": "" }] },
            "note": { "type": "string", "compliance": [{ "metadataType": "PII", "details": "" }] }
          }
        }
        """);

    InMemoryEncryptionKeyStorage _keys;
    Encryption _encryption;
    ReadModelsCompliance _compliance;
    IDictionary<string, object?> _released;
    IDictionary<string, object?> _releasedFromEarlierVersion;
    string _storedReference;

    void Establish()
    {
        _keys = new InMemoryEncryptionKeyStorage();
        _encryption = new Encryption();
        var handler = new PIICompliancePropertyValueHandler(new ManagedEncryptionKeyProvisioner(_keys, _encryption), _keys, _encryption);
        var manager = new JsonSchemaMetadataManager(new KnownInstancesOf<IJsonSchemaMetadataValueHandler>(handler), NullLogger<JsonSchemaMetadataManager>.Instance);
        _compliance = new ReadModelsCompliance(manager, new ExpandoObjectConverter(new TypeFormats()));
    }

    async Task Because()
    {
        var instance = new ExpandoObject();
        foreach (var (property, value) in _values)
        {
            ((IDictionary<string, object?>)instance)[property] = value;
        }

        var stored = await _compliance.Apply("store", "namespace", _schema, Subject, instance);
        _released = await _compliance.Release("store", "namespace", _schema, stored);

        var key = (await _keys.TryGetLatestFor("store", "namespace", Subject))!;
        _storedReference = Decrypt(key, ((IDictionary<string, object?>)stored)["reference"]!);

        foreach (var property in _values.Keys.Where(property => property != "note"))
        {
            var quoted = JsonValue.Create(JsonSerializer.Serialize(_values[property]));
            ((IDictionary<string, object?>)stored)[property] = ProtectedValueCodec.Encrypt(_encryption, key.Key, quoted, key.Revision, new("store", "namespace", Subject)).GetValue<string>();
        }

        _releasedFromEarlierVersion = await _compliance.Release("store", "namespace", _schema, stored);
    }

    [Fact] void should_protect_the_plain_text_of_a_guid() => _storedReference.ShouldEqual("6f0c1a52-3a3c-4c58-9d5e-0d6d1c0f7a11");

    [Theory]
    [InlineData("reference")]
    [InlineData("recordedAt")]
    [InlineData("bornOn")]
    [InlineData("wakesAt")]
    [InlineData("slept")]
    [InlineData("note")]
    void should_release_the_original_value(string property) => _released[property].ShouldEqual(_values[property]);

    [Theory]
    [InlineData("reference")]
    [InlineData("recordedAt")]
    [InlineData("bornOn")]
    [InlineData("wakesAt")]
    [InlineData("slept")]
    [InlineData("note")]
    void should_release_the_original_value_an_earlier_version_stored(string property) => _releasedFromEarlierVersion[property].ShouldEqual(_values[property]);

    string Decrypt(EncryptionKeyAtRevision key, object value) =>
        Encoding.UTF8.GetString(_encryption.Decrypt(Convert.FromBase64String((string)value), key.Key));
}
