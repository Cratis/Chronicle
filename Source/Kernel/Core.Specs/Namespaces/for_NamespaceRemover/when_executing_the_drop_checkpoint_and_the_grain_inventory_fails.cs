// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Namespaces.for_NamespaceRemover;

public class when_executing_the_drop_checkpoint_and_the_grain_inventory_fails : given.a_namespace_remover
{
    Exception _error;

    void Establish() => _grainDeactivation.RequestDeactivationOf(_eventStore, _namespace, Arg.Any<TimeSpan>()).Returns(Task.FromException<Task>(new InvalidOperationException("silo unavailable")));

    async Task Because() => _error = await Catch.Exception(() => _remover.Execute(_eventStore, _namespace, NamespaceRemovalStage.Drop));

    [Fact] void should_not_fail_the_checkpoint() => _error.ShouldBeNull();
    [Fact] async Task should_still_drop_the_data() => await _eventStoreStorage.Received(1).DropNamespace(_namespace);
}
