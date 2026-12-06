// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sinks.for_ReplayContainerNames;

public class when_checking_the_reserved_prefix : Specification
{
    [Theory]
    [InlineData("replay-x", true)]
    [InlineData("Replay-X", true)]
    [InlineData("replayed-read-models", false)]
    [InlineData("replay", false)]
    public void should_only_reserve_the_replay_prefix(string name, bool reserved) => ReplayContainerNames.HasReservedPrefix(name).ShouldEqual(reserved);
}
