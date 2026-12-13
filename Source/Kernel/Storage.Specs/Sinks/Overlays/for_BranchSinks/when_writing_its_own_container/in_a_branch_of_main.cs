// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.Storage.Sinks.Overlays.for_BranchSinks.when_writing_its_own_container;

public class in_a_branch_of_main : given.a_namespace_keeping_versions_for_its_branches
{
    Task Because() => WriteIn(_branchOfMain);

    [Fact] async Task should_write_to_its_own_container() => await _namespaceSinks.Received(1).GetFor(Arg.Is<ReadModelDefinition>(_ => _.ContainerName.Value == $"orders~{_branchOfMain.Suffix.Value}"));
    [Fact] async Task should_keep_no_version_for_the_branches_of_main() => await _snapshots.DidNotReceive().ForkedBefore(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<EventSequenceNumber>());
    [Fact] async Task should_not_create_a_container_suffixed_twice() => await _namespaceSinks.DidNotReceive().GetFor(Arg.Is<ReadModelDefinition>(_ => _.ContainerName.Value == $"orders~{_branchOfMain.Suffix.Value}~{_branchOfMain.Suffix.Value}"));
}
