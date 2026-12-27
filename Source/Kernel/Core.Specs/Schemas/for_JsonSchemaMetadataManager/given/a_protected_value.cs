// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;

namespace Cratis.Chronicle.Schemas.for_JsonSchemaMetadataManager.given;

public class a_protected_value : Specification
{
    protected const string Person = "person-42";
    private protected readonly SubjectProtection _protection = new();
    protected JsonSchema _schema;
    protected JsonObject _stored;

    async Task Establish()
    {
        _schema = await JsonSchema.FromJsonAsync("""{"type":"object","properties":{"value":{"type":"string","compliance":[{"metadataType":"PII","details":""}]}}}""");
        _stored = await _protection.Manager.Apply("store", "ns", _schema, Person, new JsonObject { ["value"] = "private" });
    }
}
