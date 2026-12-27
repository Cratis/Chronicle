// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Compliance;
using Cratis.Chronicle.Compliance.GDPR;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.ProtectedValues;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.Compliance;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.ReadModels.for_ReadModelsCompliance.given;

/// <summary>
/// A read model with protected identifiers, dates and free text, written with typed values as a projection does.
/// </summary>
public class protected_formatted_values : Specification
{
    protected const string Subject = "person-1";
    protected const string Note = "\"quoted by the person\"";

    protected static readonly Dictionary<string, object> _values = new()
    {
        ["reference"] = new Guid("6f0c1a52-3a3c-4c58-9d5e-0d6d1c0f7a11"),
        ["recordedAt"] = new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.FromHours(5.5)),
        ["bornOn"] = new DateOnly(1990, 5, 6),
        ["wakesAt"] = new TimeOnly(6, 30, 15),
        ["slept"] = TimeSpan.FromMinutes(450),
        ["note"] = Note
    };

    protected readonly JsonSchema _schema = JsonSchema.FromJson(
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

    protected InMemoryEncryptionKeyStorage _keys;
    protected Encryption _encryption;
    protected ReadModelsCompliance _compliance;

    void Establish()
    {
        _keys = new InMemoryEncryptionKeyStorage();
        _encryption = new Encryption();
        var handler = new PIICompliancePropertyValueHandler(new ManagedEncryptionKeyProvisioner(_keys, _encryption), _keys, _encryption);
        var manager = new JsonSchemaMetadataManager(new KnownInstancesOf<IJsonSchemaMetadataValueHandler>(handler), NullLogger<JsonSchemaMetadataManager>.Instance);
        _compliance = new ReadModelsCompliance(manager, new ExpandoObjectConverter(new TypeFormats()));
    }

    protected static ExpandoObject CreateInstance()
    {
        var instance = new ExpandoObject();
        foreach (var (property, value) in _values)
        {
            ((IDictionary<string, object?>)instance)[property] = value;
        }

        return instance;
    }
}
