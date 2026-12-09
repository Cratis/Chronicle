// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Namespaces.for_NamespaceRemovalRecovery;

public class when_reactivated_with_an_outstanding_drop : given.a_removal
{
    void Establish()
    {
        _state = _state.BeginAttempt(_clock.GetUtcNow());
        while (_state.Stage != NamespaceRemovalStage.Drop)
        {
            _state = _state.CompleteStage(_clock.GetUtcNow()).IssueStage();
        }
    }

    Task Because() => CreateRecovery().Tick(_name);

    [Fact] void should_issue_the_drop_again_in_a_new_attempt() => _effects[0].ShouldEqual(NamespaceRemovalStage.Drop);
    [Fact] void should_count_the_new_attempt() => _state.TotalAttempts.ShouldEqual(2);
    [Fact] void should_finish_removed() => _state.Status.ShouldEqual(NamespaceLifecycleStatus.Removed);
}
