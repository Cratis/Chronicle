// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Namespaces.for_NamespaceRemovalRecovery;

public class when_a_drop_fails : given.a_removal
{
    void Establish() => _execute = state => state.Stage == NamespaceRemovalStage.Drop
        ? Task.FromException(new InvalidOperationException("drop outcome unknown"))
        : Task.CompletedTask;

    async Task Because()
    {
        await _recovery.Tick(_name);
        _clock.Advance(TimeSpan.FromMinutes(1));
        await CreateRecovery().Tick(_name);
    }

    [Fact] void should_retry_the_drop_in_the_next_attempt() => _effects.Count(_ => _ == NamespaceRemovalStage.Drop).ShouldEqual(2);
    [Fact] void should_keep_the_removal_going() => _state.Status.ShouldEqual(NamespaceLifecycleStatus.Closing);
    [Fact] void should_record_the_failure() => _state.LastFailure.ShouldEqual("NamespaceRemovalFailed");
    [Fact] void should_not_delete_the_listing() => _effects.Contains(NamespaceRemovalStage.DeleteListing).ShouldBeFalse();
}
