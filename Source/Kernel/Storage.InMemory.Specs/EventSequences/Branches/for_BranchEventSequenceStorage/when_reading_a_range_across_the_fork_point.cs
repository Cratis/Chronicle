// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.InMemory.EventSequences.Branches.for_BranchEventSequenceStorage;

public class when_reading_a_range_across_the_fork_point : given.a_branch_of_an_event_log
{
    IEnumerable<string> _events;

    async Task Because() => _events = (await ReadAll(await _branch.GetRange(1UL, 2UL))).Select(Describe);

    [Fact] void should_read_both_sides_of_the_fork_point() => _events.ShouldEqualInOrder(["1: b", "2: a"]);
}
