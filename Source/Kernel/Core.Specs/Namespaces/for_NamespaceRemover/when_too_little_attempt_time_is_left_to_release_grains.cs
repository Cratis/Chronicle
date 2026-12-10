// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Namespaces.for_NamespaceRemover;

public class when_too_little_attempt_time_is_left_to_release_grains : given.a_namespace_remover
{
    NamespaceLifecycle _state;

    void Establish() => _state = NamespaceLifecycle.Open(_namespace, NamespaceIncarnationId.New(), DateTimeOffset.UtcNow)
        .BeginRemoval(Guid.NewGuid(), DateTimeOffset.UtcNow)
        .BeginAttempt(DateTimeOffset.UtcNow.AddSeconds(-29.5)) with { Stage = NamespaceRemovalStage.Drop };

    Task Because() => _remover.ExecuteForIncarnation(_eventStore, _state);

    [Fact] async Task should_skip_the_grain_inventory() => await _grainDeactivation.DidNotReceive().RequestDeactivationOf(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<TimeSpan>());
    [Fact] async Task should_still_drop_the_data() => await _eventStoreStorage.Received(1).DropNamespace(_namespace);
}
