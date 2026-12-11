// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.InMemory.EventSequences.Branches.for_BranchEventSequenceStorage;

public class when_reading_after_the_fork_point : given.a_branch_of_an_event_log
{
    IEnumerable<string> _events;

    async Task Because() => _events = (await ReadAll(await _branch.GetFromSequenceNumber(ForkPoint + 1))).Select(Describe);

    [Fact] void should_read_only_the_branch() => _events.ShouldEqualInOrder(["2: a", "3: c"]);
}
