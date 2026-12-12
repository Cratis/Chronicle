// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.Storage.Sinks.Overlays.for_BranchSinks.when_getting_a_sink;

public class in_a_branch_of_a_rehearsal : given.branch_sinks
{
    static readonly BranchScope _scope = BranchScope.ForBranch("tenant-a", "Staging", "run-1");
    ISink _sink;

    async Task Because() => _sink = await SinksFor(_scope).GetFor(_orders);

    [Fact] void should_overlay_the_origin() => _sink.ShouldBeOfExactType<OverlaySink>();
    [Fact] async Task should_write_to_a_container_suffixed_with_the_branch() => await _namespaceSinks.Received(1).GetFor(Arg.Is<ReadModelDefinition>(_ => _.ContainerName.Value == _scope.Suffix.Apply("orders")));
    [Fact] async Task should_read_through_to_the_rehearsal() => await _rehearsalSinks.Received(1).GetFor(Arg.Is<ReadModelDefinition>(_ => _.ContainerName.Value == "orders"));
}
