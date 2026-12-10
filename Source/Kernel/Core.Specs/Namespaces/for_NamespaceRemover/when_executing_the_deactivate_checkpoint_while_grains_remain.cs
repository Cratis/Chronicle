// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Namespaces.for_NamespaceRemover;

public class when_executing_the_deactivate_checkpoint_while_grains_remain : given.a_namespace_remover
{
    NamespaceRemovalStageOutcome _outcome;

    void Establish() => _grainDeactivation.TryDrain(_eventStore, _namespace, Arg.Any<TimeSpan>()).Returns(false);

    async Task Because() => _outcome = await _remover.ExecuteForIncarnation(_eventStore, InStage(NamespaceRemovalStage.Deactivate));

    [Fact] void should_wait_for_them_to_deactivate() => _outcome.ShouldEqual(NamespaceRemovalStageOutcome.Waiting);
    [Fact] async Task should_not_drop_the_data() => await _eventStoreStorage.DidNotReceive().DropNamespace(_namespace);
}
