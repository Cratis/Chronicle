// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Chronicle.Dynamic.for_KeyValueEquality;

public class when_comparing_an_integer_with_fractional_json_values : Specification
{
    readonly JsonElement[] _keys = [JsonSerializer.SerializeToElement(1.1m), JsonSerializer.SerializeToElement("1.1")];
    (bool Forward, bool Reverse)[] _matches;

    void Because() => _matches = _keys.Select(key => (KeyValueEquality.AreEqual(1, key), KeyValueEquality.AreEqual(key, 1))).ToArray();

    [Fact] void should_not_match_when_stored_as_an_integer() => _matches.ShouldEachConformTo(match => !match.Forward);
    [Fact] void should_not_match_when_looking_up_an_integer() => _matches.ShouldEachConformTo(match => !match.Reverse);
}
