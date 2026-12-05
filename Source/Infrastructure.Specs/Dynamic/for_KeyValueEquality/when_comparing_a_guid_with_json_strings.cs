// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Chronicle.Dynamic.for_KeyValueEquality;

public class when_comparing_a_guid_with_json_strings : Specification
{
    readonly Guid _key = Guid.Parse("5d876adf-f7cd-474e-8bb4-2af36b01d1e6");
    (bool Forward, bool Reverse)[] _matches;

    void Because() => _matches = new[] { _key.ToString("N"), _key.ToString("D").ToUpperInvariant() }
        .Select(text => JsonSerializer.SerializeToElement(text))
        .Select(json => (KeyValueEquality.AreEqual(_key, json), KeyValueEquality.AreEqual(json, _key))).ToArray();

    [Fact] void should_match_when_stored_as_a_guid() => _matches.ShouldEachConformTo(match => match.Forward);
    [Fact] void should_match_when_looking_up_a_guid() => _matches.ShouldEachConformTo(match => match.Reverse);
}
