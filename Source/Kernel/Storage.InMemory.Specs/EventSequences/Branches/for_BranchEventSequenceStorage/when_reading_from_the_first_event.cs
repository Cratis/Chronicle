// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Storage.InMemory.EventSequences.Branches.for_BranchEventSequenceStorage;

public class when_reading_from_the_first_event : given.a_branch_of_an_event_log
{
    IEnumerable<string> _events;

    async Task Because() => _events = (await ReadAll(await _branch.GetFromSequenceNumber(EventSequenceNumber.First))).Select(Describe);

    [Fact] void should_read_the_origin_up_to_the_fork_point_and_then_the_branch() => _events.ShouldEqualInOrder(["0: a", "1: b", "2: a", "3: c"]);
}
