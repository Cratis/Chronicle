// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Namespaces.for_NamespaceRemover;

public class when_executing_the_drop_checkpoint : given.a_namespace_remover
{
    NamespaceRemovalStageOutcome _outcome;

    async Task Because() => _outcome = await _remover.ExecuteForIncarnation(_eventStore, InStage(NamespaceRemovalStage.Drop));

    [Fact] async Task should_drop_the_data() => await _eventStoreStorage.Received(1).DropNamespaceForIncarnation(Arg.Is<NamespaceLifecycle>(state => state.Namespace == _namespace));
    [Fact] void should_complete() => _outcome.ShouldEqual(NamespaceRemovalStageOutcome.Completed);

    [Fact] async Task should_not_touch_the_grains() => await _grainDeactivation.DidNotReceive().TryDrain(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<TimeSpan>());
}
