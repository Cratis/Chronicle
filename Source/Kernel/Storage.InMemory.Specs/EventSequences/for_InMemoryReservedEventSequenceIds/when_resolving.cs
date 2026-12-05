// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;

namespace Cratis.Chronicle.Storage.InMemory.EventSequences.for_InMemoryReservedEventSequenceIds;

public class when_resolving : Specification
{
    [Theory]
    [InlineData("SYSTEM")]
    [InlineData("inbox-store")]
    [InlineData("orders")]
    public async Task should_not_alias_any_built_in_sequence(string id) =>
        (await new InMemoryReservedEventSequenceIds().WellKnownDestinationOf("store", "ns", new EventSequenceId(id))).ShouldBeNull();
}
