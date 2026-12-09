// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Namespaces.for_NamespaceRemover;

public class when_removing_a_namespace_with_active_grains : given.a_namespace_remover
{
    async Task Because() => await _remover.Remove(_eventStore, _namespace);

    [Fact] void should_deactivate_the_grains_of_the_namespace_before_dropping_its_data() => Received.InOrder(() =>
    {
        _ = _grainDeactivation.DeactivateGrainsOf(_eventStore, _namespace, waitUntilDeactivated: true);
        _ = _eventStoreStorage.DropNamespace(_namespace);
    });

    [Fact] void should_forget_any_namespace_registration_that_raced_removal() => Received.InOrder(() =>
    {
        _ = _namespaces.Forget(_namespace);
        _ = _observer.Unsubscribe();
        _ = _namespaceRecords.Delete(_namespace);
        _ = _namespaces.Forget(_namespace);
    });

    [Fact] void should_deactivate_the_grains_of_the_namespace_again_after_deleting_it() => Received.InOrder(() =>
    {
        _ = _grainDeactivation.DeactivateGrainsOf(_eventStore, _namespace, waitUntilDeactivated: true);
        _ = _grainDeactivation.DeactivateGrainsOf(_eventStore, _namespace, waitUntilDeactivated: false);
        _ = _eventStoreStorage.DropNamespace(_namespace);
        _ = _namespaceRecords.Delete(_namespace);
        _ = _grainDeactivation.DeactivateGrainsOf(_eventStore, _namespace, waitUntilDeactivated: false);
    });
}
