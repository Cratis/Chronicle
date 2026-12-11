// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Namespaces.for_NamespaceRemovalRecovery;

public class when_the_cache_release_wait_expires_across_a_restart : given.a_removal
{
    int _attemptsBeforeRestart;

    void Establish()
    {
        _state = _state.BeginAttempt(_clock.GetUtcNow()) with { Stage = NamespaceRemovalStage.VerifyDropped };
        _state = _state.DeferStage("NamespaceCachesNotForgotten");
        _attemptsBeforeRestart = _state.TotalAttempts;
        _clock.Advance(_state.Deadline!.Value - _clock.GetUtcNow() + TimeSpan.FromSeconds(1));
        _recovery = CreateRecovery();
    }

    Task Because() => _recovery.Tick(_name);

    [Fact] void should_complete_the_removal() => _state.Status.ShouldEqual(NamespaceLifecycleStatus.Removed);
    [Fact] void should_preserve_the_cache_release_failure() => _state.LastFailure.ShouldEqual("NamespaceCachesNotForgotten");
    [Fact] void should_only_delete_the_listing() => _effects.ShouldEqual([NamespaceRemovalStage.DeleteListing]);
    [Fact] void should_not_consume_another_attempt() => _state.TotalAttempts.ShouldEqual(_attemptsBeforeRestart);
}
