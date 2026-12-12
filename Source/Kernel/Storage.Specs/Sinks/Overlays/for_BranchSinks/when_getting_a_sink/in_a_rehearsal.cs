// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.Storage.Sinks.Overlays.for_BranchSinks.when_getting_a_sink;

public class in_a_rehearsal : given.branch_sinks
{
    ISink _sink;

    async Task Because() => _sink = await SinksFor(BranchScope.ForRehearsal("tenant-a", "Staging")).GetFor(_orders);

    [Fact] void should_overlay_the_origin() => _sink.ShouldBeOfExactType<OverlaySink>();
    [Fact] async Task should_write_to_a_suffixed_container_next_to_the_namespace() => await _namespaceSinks.Received(1).GetFor(Arg.Is<ReadModelDefinition>(_ => _.ContainerName.Value == "orders~staging"));
    [Fact] async Task should_read_through_to_the_namespace() => await _namespaceSinks.Received(1).GetFor(Arg.Is<ReadModelDefinition>(_ => _.ContainerName.Value == "orders"));
}
