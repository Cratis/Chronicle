// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Dynamic.for_KeyValueEquality;

public class when_comparing_a_guid_with_its_text_representations : Specification
{
    readonly Guid _key = Guid.Parse("5d876adf-f7cd-474e-8bb4-2af36b01d1e6");
    readonly string[] _formats = ["D", "N", "B", "P", "X"];
    (bool Forward, bool Reverse)[] _matches;

    void Because() => _matches = _formats.Select(format => _key.ToString(format))
        .Select(text => (KeyValueEquality.AreEqual(_key, text), KeyValueEquality.AreEqual(text, _key))).ToArray();

    [Fact] void should_match_when_stored_as_a_guid() => _matches.ShouldEachConformTo(match => match.Forward);
    [Fact] void should_match_when_looking_up_a_guid() => _matches.ShouldEachConformTo(match => match.Reverse);
}
