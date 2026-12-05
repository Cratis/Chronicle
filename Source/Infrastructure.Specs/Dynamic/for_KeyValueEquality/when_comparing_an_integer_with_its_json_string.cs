// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Chronicle.Dynamic.for_KeyValueEquality;

public class when_comparing_an_integer_with_its_json_string : Specification
{
    readonly JsonElement _json = JsonSerializer.SerializeToElement("1");
    bool _forward;
    bool _reverse;

    void Because()
    {
        _forward = KeyValueEquality.AreEqual(1, _json);
        _reverse = KeyValueEquality.AreEqual(_json, 1);
    }

    [Fact] void should_match_when_stored_as_an_integer() => _forward.ShouldBeTrue();
    [Fact] void should_match_when_looking_up_an_integer() => _reverse.ShouldBeTrue();
}
