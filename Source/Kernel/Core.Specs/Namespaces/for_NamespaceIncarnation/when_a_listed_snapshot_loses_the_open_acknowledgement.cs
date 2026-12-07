// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Namespaces.for_NamespaceIncarnation;

public class when_a_listed_snapshot_loses_the_open_acknowledgement : given.an_owner
{
    readonly TimeoutException _lostReply = new();
    NamespaceLifecycle _reserved;

    void Establish()
    {
        _listing.Add(new(_name, _clock.GetUtcNow()));
        _lifecycle.TryWrite(_name, Arg.Any<long?>(), Arg.Is<NamespaceLifecycle>(_ => _.Status == NamespaceLifecycleStatus.Open))
            .Returns(_ => Task.FromException<bool>(_lostReply), call =>
            {
                _state = call.Arg<NamespaceLifecycle>();
                return Task.FromResult(true);
            });
    }

    async Task Because()
    {
        (await Catch.Exception(() => _owner.TryOpenListedFirstIncarnation(_name))).ShouldEqual(_lostReply);
        _reserved = _state;
        await _owner.Wake();
    }

    [Fact] void should_open_the_reserved_identity_without_notifying_again()
    {
        _reserved.Status.ShouldEqual(NamespaceLifecycleStatus.Preparing);
        _state.Status.ShouldEqual(NamespaceLifecycleStatus.Open);
        _state.Incarnation.ShouldEqual(_reserved.Incarnation);
        _listing.Count.ShouldEqual(1);
    }

    [Fact] async Task should_not_emit_a_creation_notification() => await _system.DidNotReceive().Append(
        Arg.Any<EventSourceId>(), Arg.Any<object>(), default, default, default, default, default, default, default);
}
