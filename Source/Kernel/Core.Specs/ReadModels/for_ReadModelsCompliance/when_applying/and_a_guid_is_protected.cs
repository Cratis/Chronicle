// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Text;

namespace Cratis.Chronicle.ReadModels.for_ReadModelsCompliance.when_applying;

public class and_a_guid_is_protected : given.protected_formatted_values
{
    ExpandoObject _instance;
    IDictionary<string, object?> _stored;

    void Establish() => _instance = CreateInstance();

    async Task Because() => _stored = await _compliance.Apply("store", "namespace", _schema, Subject, _instance);

    [Fact] async Task should_protect_its_plain_text() => (await Decrypt("reference")).ShouldEqual("6f0c1a52-3a3c-4c58-9d5e-0d6d1c0f7a11");

    async Task<string> Decrypt(string property)
    {
        var key = (await _keys.TryGetLatestFor("store", "namespace", Subject))!;
        return Encoding.UTF8.GetString(_encryption.Decrypt(Convert.FromBase64String((string)_stored[property]!), key.Key));
    }
}
