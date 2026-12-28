// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Text.Json.Nodes;
using Cratis.Chronicle.ProtectedValues;

namespace Cratis.Chronicle.ReadModels.for_ReadModelsCompliance.when_releasing;

public class and_an_earlier_version_protected_formatted_values_with_quotes : given.protected_formatted_values
{
    static readonly Dictionary<string, string> _quoted = new()
    {
        ["reference"] = "\"6f0c1a52-3a3c-4c58-9d5e-0d6d1c0f7a11\"",
        ["recordedAt"] = "\"2026-01-02T03:04:05+05:30\"",
        ["bornOn"] = "\"1990-05-06T12:00:00\"",
        ["wakesAt"] = "\"0001-01-01T06:30:15\""
    };

    ExpandoObject _stored;
    IDictionary<string, object?> _released;

    async Task Establish()
    {
        // Protecting a value creates the key and records whose values these are.
        _stored = new ExpandoObject();
        ((IDictionary<string, object?>)_stored)["note"] = Note;
        _stored = await _compliance.Apply("store", "namespace", _schema, Subject, _stored);
        var key = (await _keys.TryGetLatestFor("store", "namespace", Subject))!;
        foreach (var (property, text) in _quoted)
        {
            ((IDictionary<string, object?>)_stored)[property] = ProtectedValueCodec.Encrypt(_encryption, key.Key, JsonValue.Create(text), key.Revision, new("store", "namespace", Subject)).GetValue<string>();
        }
    }

    async Task Because() => _released = await _compliance.Release("store", "namespace", _schema, _stored);

    [Theory]
    [InlineData("reference")]
    [InlineData("recordedAt")]
    [InlineData("bornOn")]
    [InlineData("wakesAt")]
    void should_release_the_original_value(string property) => _released[property].ShouldEqual(_values[property]);

    [Fact] void should_keep_the_quotes_of_free_text() => _released["note"].ShouldEqual(Note);
}
