// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Chronicle.Discovery.for_ArtifactIdentityDriftDetected;

public class when_constructed_with_heuristic_findings
{
    [Fact]
    void should_keep_the_original_identities_and_recovery_options_available()
    {
        const string former = "Old.HandleOrder";
        const string current = "New.HandleOrder";
        var finding = new ArtifactIdentityDrift(ArtifactKind.Reactor, former, current);
        var (kind, previousId, currentId) = finding;
        var exception = new ArtifactIdentityDriftDetected(ImmutableList.Create(finding));

        (kind, previousId, currentId).ShouldEqual((ArtifactKind.Reactor, former, current));
        finding.DeclaredRename.ShouldBeNull();
        exception.Message.Contains(former, StringComparison.Ordinal).ShouldBeTrue();
        exception.Message.Contains(current, StringComparison.Ordinal).ShouldBeTrue();
        exception.Message.Contains("[Reactor(", StringComparison.Ordinal).ShouldBeTrue();
        exception.Message.Contains("Observers.Remove(", StringComparison.Ordinal).ShouldBeTrue();
    }
}
