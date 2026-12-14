// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Namespaces.for_NamespaceRemover;

public class when_the_lifecycle_is_between_attempts_while_waiting_for_removal : given.a_namespace_remover
{
    INamespaceLifecycleStorage _lifecycles;
    NamespaceLifecycle _closing;
    Exception _error;

    void Establish()
    {
        var opened = NamespaceLifecycle.Open(_namespace, new NamespaceIncarnationId(Guid.NewGuid()), DateTimeOffset.UtcNow);
        _closing = opened.BeginRemoval(Guid.NewGuid(), DateTimeOffset.UtcNow) with { AttemptInProgress = false, RetryAt = DateTimeOffset.UtcNow.AddSeconds(2) };
        _incarnations.SupportsLifecycle(_eventStore).Returns(true);
        _incarnations.Remove(_eventStore, _namespace).Returns(Task.FromException(new NamespaceClosing(_namespace)));
        _lifecycles = Substitute.For<INamespaceLifecycleStorage>();
        _lifecycles.Get(_namespace).Returns(_closing, _closing, _closing with { Status = NamespaceLifecycleStatus.Removed });
        var capability = Substitute.For<IHaveNamespaceIncarnations>();
        capability.NamespaceLifecycles.Returns(_lifecycles);
        _incarnations.GetStorage(_eventStore).Returns(capability);
    }

    async Task Because() => _error = await Catch.Exception(() => _remover.Remove(_eventStore, _namespace));

    [Fact] void should_wait_for_the_next_attempt_and_return_once_removed() => _error.ShouldBeNull();
}
