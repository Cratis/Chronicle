// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Occurrences.for_OccurrenceClaimSelection;

public class when_sizing_the_pending_window
{
    [Theory]
    [InlineData(1, 10, 4, 3)]
    [InlineData(1, 2, 4, 2)]
    [InlineData(4, 10, 4, 0)]
    [InlineData(5, 10, 4, 0)]
    [InlineData(0, -1, 4, 0)]
    void should_bound_pending_work_by_spare_capacity_and_claim_count(int leased, int max, int maxInFlight, int expected) =>
        OccurrenceClaimSelection.PendingWindow(leased, max, maxInFlight).ShouldEqual(expected);
}
