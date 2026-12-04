// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Dynamic.for_KeyValueEquality;

public class when_comparing_nearby_double_and_decimal_keys : Specification
{
    readonly (double Double, decimal Decimal)[] _keys = [(double.BitIncrement(0.23d), 0.23m), (0.23d, 0.230000000000000001m)];
    (bool Forward, bool Reverse)[] _matches;

    void Because() => _matches = _keys.Select(key => (KeyValueEquality.AreEqual(key.Double, key.Decimal), KeyValueEquality.AreEqual(key.Decimal, key.Double))).ToArray();

    [Fact] void should_not_match_when_stored_as_a_double() => _matches.ShouldEachConformTo(match => !match.Forward);
    [Fact] void should_not_match_when_stored_as_a_decimal() => _matches.ShouldEachConformTo(match => !match.Reverse);
}
