// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Events.Constraints.for_UniqueConstraintInstant.when_converting_to_utc;

public class and_the_value_is_local : Specification
{
    readonly DateTime _expected = new(2025, 1, 2, 3, 4, 5, DateTimeKind.Utc);
    bool _converted;
    DateTime _utc;

    void Because() => _converted = UniqueConstraintInstant.TryGetUtc(_expected.ToLocalTime(), out _utc);

    [Fact] void should_use_the_utc_instant() => (_converted, _utc.Kind, _utc).ShouldEqual((true, DateTimeKind.Utc, _expected));
}
