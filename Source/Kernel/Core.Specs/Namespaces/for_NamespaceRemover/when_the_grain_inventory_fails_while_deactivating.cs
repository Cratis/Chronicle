// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Namespaces.for_NamespaceRemover;

public class when_the_grain_inventory_fails_while_deactivating : given.a_namespace_remover
{
    Exception _error;

    void Establish() => _grainDeactivation.TryDrain(_eventStore, _namespace, Arg.Any<TimeSpan>()).Returns(Task.FromException<bool>(new InvalidOperationException("silo unavailable")));

    async Task Because() => _error = await Catch.Exception(() => _remover.ExecuteForIncarnation(_eventStore, InStage(NamespaceRemovalStage.Deactivate)));

    [Fact] void should_fail_the_checkpoint() => _error.ShouldNotBeNull();
    [Fact] async Task should_not_drop_the_data() => await _eventStoreStorage.DidNotReceive().DropNamespace(_namespace);
}
