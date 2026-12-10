// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Namespaces.for_NamespaceRemover;

public class when_releasing_grains_is_cancelled_by_the_caller : given.a_namespace_remover
{
    Exception _error;

    void Establish() => _grainDeactivation.RequestDeactivationOf(_eventStore, _namespace, Arg.Any<TimeSpan>()).Returns(Task.FromException<Task>(new OperationCanceledException()));

    async Task Because() => _error = await Catch.Exception(() => _remover.Execute(_eventStore, _namespace, NamespaceRemovalStage.Drop));

    [Fact] void should_fail_the_checkpoint() => _error.ShouldNotBeNull();
    [Fact] async Task should_not_drop_the_data() => await _eventStoreStorage.DidNotReceive().DropNamespace(_namespace);
}
