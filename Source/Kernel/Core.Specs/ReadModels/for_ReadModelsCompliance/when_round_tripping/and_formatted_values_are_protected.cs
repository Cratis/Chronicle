// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Text;

namespace Cratis.Chronicle.ReadModels.for_ReadModelsCompliance.when_round_tripping;

public class and_formatted_values_are_protected : given.protected_formatted_values
{
    IDictionary<string, object?> _stored;
    IDictionary<string, object?> _released;
    string _storedReference;

    async Task Because()
    {
        var instance = new ExpandoObject();
        foreach (var (property, value) in _values)
        {
            ((IDictionary<string, object?>)instance)[property] = value;
        }

        var stored = await _compliance.Apply("store", "namespace", _schema, Subject, instance);
        _stored = stored;
        _released = await _compliance.Release("store", "namespace", _schema, stored);

        var key = (await _keys.TryGetLatestFor("store", "namespace", Subject))!;
        _storedReference = Encoding.UTF8.GetString(_encryption.Decrypt(Convert.FromBase64String((string)_stored["reference"]!), key.Key));
    }

    [Fact] void should_protect_the_plain_text_of_a_guid() => _storedReference.ShouldEqual("6f0c1a52-3a3c-4c58-9d5e-0d6d1c0f7a11");

    [Fact] void should_keep_the_offset() => ((DateTimeOffset)_released["recordedAt"]!).Offset.ShouldEqual(TimeSpan.FromHours(5.5));

    [Theory]
    [InlineData("reference")]
    [InlineData("recordedAt")]
    [InlineData("bornOn")]
    [InlineData("wakesAt")]
    [InlineData("slept")]
    [InlineData("note")]
    void should_release_the_original_value(string property) => _released[property].ShouldEqual(_values[property]);
}
