// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Namespaces.for_NamespaceRemover;

public class when_executing_the_deactivate_checkpoint_before_every_silo_forgot_the_namespace : given.a_namespace_remover
{
    NamespaceRemovalStageOutcome _outcome;

    void Establish()
    {
        _cacheRelease.TryForgetEverywhere(_eventStore, _namespace, Arg.Any<TimeSpan>()).Returns(false);
        _grainDeactivation.TryDrain(_eventStore, _namespace, Arg.Any<TimeSpan>()).Returns(true);
    }

    async Task Because() => _outcome = await _remover.ExecuteForIncarnation(_eventStore, InStage(NamespaceRemovalStage.Deactivate));

    [Fact] void should_wait_for_acknowledgement() => _outcome.ShouldEqual(NamespaceRemovalStageOutcome.Waiting);
    [Fact] async Task should_not_take_an_inventory() => await _grainDeactivation.DidNotReceive().TryDrain(_eventStore, _namespace, Arg.Any<TimeSpan>());
}
