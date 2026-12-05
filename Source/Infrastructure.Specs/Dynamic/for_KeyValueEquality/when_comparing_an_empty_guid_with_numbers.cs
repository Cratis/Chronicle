// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Dynamic.for_KeyValueEquality;

public class when_comparing_an_empty_guid_with_numbers : Specification
{
    readonly int[] _keys = [1, 2];
    (bool Forward, bool Reverse)[] _matches;

    void Because() => _matches = _keys.Select(key => (KeyValueEquality.AreEqual(Guid.Empty, key), KeyValueEquality.AreEqual(key, Guid.Empty))).ToArray();

    [Fact] void should_not_match_when_stored_as_a_guid() => _matches.ShouldEachConformTo(match => !match.Forward);
    [Fact] void should_not_match_when_looking_up_a_guid() => _matches.ShouldEachConformTo(match => !match.Reverse);
}
