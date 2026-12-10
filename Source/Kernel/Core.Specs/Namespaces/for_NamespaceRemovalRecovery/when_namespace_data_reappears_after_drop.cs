// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Namespaces.for_NamespaceRemovalRecovery;

public class when_namespace_data_reappears_after_drop : given.removal_with_a_deactivation_writer
{
    void Establish() => _recreateOnFirstDrop = true;

    Task Because() => _recovery.Tick(_name);

    [Fact] void should_drain_the_namespace_again_before_repeating_the_drop() => _effects
        .Where(stage => stage is NamespaceRemovalStage.Deactivate or NamespaceRemovalStage.Drop)
        .ShouldEqual([NamespaceRemovalStage.Deactivate, NamespaceRemovalStage.Drop, NamespaceRemovalStage.Deactivate, NamespaceRemovalStage.Drop]);
    [Fact] void should_only_finish_with_no_namespace_data() =>
        (_state.Status, _dataExists).ShouldEqual((NamespaceLifecycleStatus.Removed, false));
}
