// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sinks.for_ReplayContainerNames.when_finding_a_shared_name;

public class and_the_other_is_the_promoting_collection : Specification
{
    [Theory]
    [InlineData("orders", "replay-orders-promoting", "replay-orders-promoting")]
    public void should_find_the_expected_overlap(string container, string other, string? expected) =>
        ReplayContainerNames.SharedName(container, other).ShouldEqual(expected);
}
