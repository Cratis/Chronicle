// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Namespaces.for_NamespaceRemover;

public class when_executing_the_drop_checkpoint : given.a_namespace_remover
{
    async Task Because() => await _remover.Execute(_eventStore, _namespace, NamespaceRemovalStage.Drop);

    [Fact] void should_release_the_grains_of_the_namespace_without_waiting_before_dropping_its_data() => Received.InOrder(() =>
    {
        _ = _grainDeactivation.DeactivateGrainsOf(_eventStore, _namespace, waitUntilDeactivated: false);
        _ = _eventStoreStorage.DropNamespace(_namespace);
    });

    [Fact] async Task should_not_wait_for_the_grains_to_deactivate() => await _grainDeactivation.DidNotReceive().DeactivateGrainsOf(_eventStore, _namespace, waitUntilDeactivated: true);
}
