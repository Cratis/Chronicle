// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Namespaces.for_NamespaceRemover;

public class when_too_little_attempt_time_is_left_to_verify_the_drop : given.a_namespace_remover
{
    [Theory]
    [InlineData("NamespaceCachesNotForgotten", false, NamespaceRemovalStageOutcome.Waiting)]
    [InlineData("NamespaceCachesNotForgotten", true, NamespaceRemovalStageOutcome.RequiresDeactivation)]
    [InlineData("", false, NamespaceRemovalStageOutcome.RequiresDeactivation)]
    public async Task should_skip_release_and_only_keep_waiting_for_cache_acknowledgements(string lastFailure, bool dataRemains, NamespaceRemovalStageOutcome expected)
    {
        _eventStoreStorage.NamespaceDataRemains(_namespace).Returns(dataRemains);
        var now = DateTimeOffset.UtcNow;
        var state = NamespaceLifecycle.Open(_namespace, NamespaceIncarnationId.New(), now)
            .BeginRemoval(Guid.NewGuid(), now)
            .BeginAttempt(now.AddSeconds(-29.5)) with { Stage = NamespaceRemovalStage.VerifyDropped, LastFailure = lastFailure };

        var outcome = await _remover.ExecuteForIncarnation(_eventStore, state);

        outcome.ShouldEqual(expected);
        await _grainDeactivation.DidNotReceive().TryDrain(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<TimeSpan>());
        await _cacheRelease.DidNotReceive().TryForgetEverywhere(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<TimeSpan>());
    }
}
