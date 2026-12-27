// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Chronicle.Discovery;

/// <summary>
/// The exception that is thrown when Warning-level reactor or event type identity changes prevent registration under the Fail policy.
/// </summary>
/// <param name="drift">The Warning-level identity changes detected before registration.</param>
public class ArtifactIdentityDriftDetected(IImmutableList<ArtifactIdentityDrift> drift) : Exception(Describe(drift))
{
    static string Describe(IImmutableList<ArtifactIdentityDrift> drift)
    {
        var identities = string.Join("; ", drift.Select(_ => $"{_.Kind}: {_.PreviousId} -> {_.CurrentId}"));
        if (!drift.Any(_ => _.DeclaredRename is not null))
        {
            return $"Likely artifact identity changes: {identities}. " +
                "Preserve reactor positions with [Reactor(\"<previous id>\")], or remove orphaned observers with Observers.Remove(\"<previous id>\"). " +
                "Event type history remains under the previous id. Review the changes or use the Warn policy to proceed.";
        }

        var declarations = drift.Where(_ => _.DeclaredRename is not null).Select(DescribeDeclared);
        return $"Artifact identity changes: {identities}. {string.Join(" ", declarations)} " +
            "Event type history remains under the previous id. Review the changes or use the Warn policy to proceed.";
    }

    static string DescribeDeclared(ArtifactIdentityDrift finding)
    {
        var rename = finding.DeclaredRename!;
        var removal = rename.Subscription == FormerObserverSubscription.NotSubscribed
            ? $"Remove the orphan with Observers.Remove(\"{finding.PreviousId}\") if the rename is intentional."
            : "Stop the former observer's clients before cleaning it up.";
        return $"Declared rename '{finding.PreviousId}' -> '{finding.CurrentId}'. {DeclaredRenameDescription.Format(rename)} " +
            $"Pin [Reactor(\"{finding.PreviousId}\")] to keep its position. {removal}";
    }
}
