// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Dynamic.for_KeyValueEquality;

public class when_comparing_equivalent_numeric_values : Specification
{
    readonly object[] _keys = [1L, 1.0m];
    (bool Forward, bool Reverse)[] _matches;

    void Because() => _matches = _keys.Select(key => (KeyValueEquality.AreEqual(1, key), KeyValueEquality.AreEqual(key, 1))).ToArray();

    [Fact] void should_match_when_stored_as_an_int() => _matches.ShouldEachConformTo(match => match.Forward);
    [Fact] void should_match_when_looking_up_an_int() => _matches.ShouldEachConformTo(match => match.Reverse);
}
