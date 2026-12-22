// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Events.Constraints.for_UniqueConstraintInstant.when_converting_to_utc;

public class and_the_value_carries_an_offset
{
    [Theory]
    [InlineData(60)]
    [InlineData(330)]
    public void should_use_the_utc_instant(int offsetMinutes)
    {
        var instant = new DateTimeOffset(2025, 1, 2, 3, 4, 5, TimeSpan.Zero);
        var withOffset = instant.ToOffset(TimeSpan.FromMinutes(offsetMinutes));

        var converted = UniqueConstraintInstant.TryGetUtc(withOffset, out var utc);

        (converted, utc.Kind, utc).ShouldEqual((true, DateTimeKind.Utc, instant.UtcDateTime));
    }
}
