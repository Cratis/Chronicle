// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Namespaces.for_NamespaceRemover;

public class when_executing_the_cleanup_checkpoint_and_preparing_jobs_storage_fails : given.a_namespace_remover
{
    Exception _result;

    void Establish() => _namespaceStorage.PrepareJobsStorage().Returns(Task.FromException(new InvalidOperationException("jobs storage unavailable")));

    async Task Because() => _result = await Catch.Exception(() => _remover.Execute(_eventStore, _namespace, NamespaceRemovalStage.Cleanup));

    [Fact] void should_fail_with_the_preparation_error() => _result.ShouldBeOfExactType<InvalidOperationException>();
    [Fact] async Task should_not_remove_any_observer() => await _observer.DidNotReceive().Remove();
}
