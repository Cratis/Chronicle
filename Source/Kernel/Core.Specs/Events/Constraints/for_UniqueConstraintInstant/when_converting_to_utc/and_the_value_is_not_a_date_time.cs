// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Events.Constraints.for_UniqueConstraintInstant.when_converting_to_utc;

public class and_the_value_is_not_a_date_time
{
    [Theory]
    [InlineData(null)]
    [InlineData("2025-01-02T03:04:05Z")]
    public void should_not_report_a_utc_instant(string? value) => UniqueConstraintInstant.TryGetUtc(value, out _).ShouldBeFalse();
}
