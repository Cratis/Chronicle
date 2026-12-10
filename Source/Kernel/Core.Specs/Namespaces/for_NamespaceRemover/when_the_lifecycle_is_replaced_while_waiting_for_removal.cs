// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Federation.given;
using Cratis.Chronicle.Storage.Namespaces;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Namespaces.for_NamespaceRemover;

public class when_the_lifecycle_is_replaced_while_waiting_for_removal : given.a_namespace_remover
{
    TimerClock _clock;
    Exception _error;

    void Establish()
    {
        _clock = new();
        var closing = NamespaceLifecycle.Open(_namespace, new NamespaceIncarnationId(Guid.NewGuid()), _clock.GetUtcNow())
            .BeginRemoval(Guid.NewGuid(), _clock.GetUtcNow())
            .BeginAttempt(_clock.GetUtcNow());

        // A later lifecycle for the same name that reads Removed, but is not the removal this call was waiting for.
        var replaced = NamespaceLifecycle.Open(_namespace, new NamespaceIncarnationId(Guid.NewGuid()), _clock.GetUtcNow())
            .BeginRemoval(Guid.NewGuid(), _clock.GetUtcNow()) with { Status = NamespaceLifecycleStatus.Removed };
        var lifecycles = Substitute.For<INamespaceLifecycleStorage>();
        lifecycles.Get(_namespace).Returns(closing, replaced);
        var capability = Substitute.For<IHaveNamespaceIncarnations>();
        capability.NamespaceLifecycles.Returns(lifecycles);
        _incarnations.SupportsLifecycle(_eventStore).Returns(true);
        _incarnations.Remove(_eventStore, _namespace).Returns(Task.FromException(new NamespaceClosing(_namespace)));
        _incarnations.GetStorage(_eventStore).Returns(capability);
        _remover = new NamespaceRemover(_grainFactory, _storage, _reminderTable, NullLogger<NamespaceRemover>.Instance, _namespaceCasing, _grainDeactivation, Substitute.For<INamespaceCacheRelease>(), _incarnations, _clock);
    }

    async Task Because()
    {
        var removing = Catch.Exception(() => _remover.Remove(_eventStore, _namespace));
        await _clock.WaitForPendingTimer();
        _clock.Advance(TimeSpan.FromSeconds(1));
        _error = await removing;
    }

    [Fact] void should_not_report_it_as_removed() => _error.ShouldBeOfExactType<NamespaceClosing>();
}
