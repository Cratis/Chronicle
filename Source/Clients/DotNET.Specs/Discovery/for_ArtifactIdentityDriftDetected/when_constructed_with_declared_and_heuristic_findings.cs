// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Chronicle.EventSequences;

namespace Cratis.Chronicle.Discovery.for_ArtifactIdentityDriftDetected;

public class when_constructed_with_declared_and_heuristic_findings
{
    readonly string _message = new ArtifactIdentityDriftDetected(ImmutableList.Create(
        new ArtifactIdentityDrift(ArtifactKind.Reactor, "Old.Declared", "New.Declared") { DeclaredRename = new(EventSequenceId.Log, null, FormerObserverSubscription.NotSubscribed, ObserverStartPolicy.FromSequenceStart) },
        new ArtifactIdentityDrift(ArtifactKind.Reactor, "Old.Likely", "New.Likely"))).Message;

    [Theory]
    [InlineData("Old.Declared")]
    [InlineData("Old.Likely")]
    void should_say_how_to_keep_the_position_of_each_reactor(string previousId) =>
        _message.Contains($"[Reactor(\"{previousId}\")]", StringComparison.Ordinal).ShouldBeTrue();

    [Theory]
    [InlineData("Old.Declared")]
    [InlineData("Old.Likely")]
    void should_say_how_to_remove_each_orphan(string previousId) =>
        _message.Contains($"Observers.Remove(\"{previousId}\")", StringComparison.Ordinal).ShouldBeTrue();
}
