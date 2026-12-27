// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Namespaces.for_NamespaceIncarnationCoordinator;

public class when_releasing_the_predecessor_invalidates_the_marker_handle : given.a_coordinator
{
    Exception? _failure;

    void Establish()
    {
        var previous = NamespaceIncarnationId.New();
        _state = NamespaceLifecycle.Open(_name, previous, _clock.GetUtcNow()) with { Status = NamespaceLifecycleStatus.Removed };
        var oldMarker = Substitute.For<INamespaceMarkerStorage>();
        oldMarker.Get().Returns(_ => Task.FromException<NamespaceMarker?>(new ObjectDisposedException(nameof(INamespaceMarkerStorage))));
        oldMarker.TryOpen(Arg.Any<NamespaceIncarnationId>(), Arg.Any<NamespaceIncarnationId?>())
            .Returns(_ => Task.FromException<bool>(new ObjectDisposedException(nameof(INamespaceMarkerStorage))));
        var store = Substitute.For<IEventStoreStorage, IHaveNamespaceIncarnations>();
        var currentMarker = oldMarker;
        ((IHaveNamespaceIncarnations)store).GetNamespaceMarker(_name).Returns(_ => currentMarker);
        _effects.ForgetPredecessor(Arg.Any<NamespaceLifecycle>()).Returns(_ =>
        {
            currentMarker = _marker;
            return Task.CompletedTask;
        });
        _coordinator = new(_name, _lifecycle, oldMarker, _effects, _clock, store: store);
    }

    async Task Because() => _failure = await Catch.Exception(async () =>
    {
        _result = await _coordinator.Ensure(false);
        await _coordinator.Ensure(true);
    });

    [Fact] void should_reopen_and_verify_the_namespace_with_a_live_marker_handle()
    {
        _failure.ShouldBeNull();
        _result.Status.ShouldEqual(NamespaceLifecycleStatus.Open);
    }
}
