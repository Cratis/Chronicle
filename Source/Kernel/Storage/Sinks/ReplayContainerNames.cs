// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.Storage.Sinks;

/// <summary>
/// Names of containers used by the replay lifecycle.
/// </summary>
public static class ReplayContainerNames
{
    const string Prefix = "replay-";
    const string PromotingSuffix = "-promoting";

    /// <summary>Derives the replay shadow name.</summary>
    /// <param name="container">The live container.</param>
    /// <returns>The replay shadow name.</returns>
    public static string ReplayFor(string container) => $"{Prefix}{container}";

    /// <summary>Derives the name used to claim a replay shadow for promotion.</summary>
    /// <param name="container">The live container.</param>
    /// <returns>The promoting container name.</returns>
    public static string PromotingFor(string container) => $"{ReplayFor(container)}{PromotingSuffix}";

    /// <summary>Checks whether a name begins with the reserved replay prefix.</summary>
    /// <param name="container">The container name.</param>
    /// <returns>Whether the prefix is reserved, regardless of case.</returns>
    public static bool HasReservedPrefix(string container) => container.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Finds another read model whose live container owns the replay name used by all sinks,
    /// <c language="csharp">replay-&lt;container&gt;</c>. MongoDB's promoting names are only considered by <see cref="SharedName"/>.
    /// </summary>
    /// <param name="container">The container being replayed.</param>
    /// <param name="readModel">The identifier of the read model being replayed.</param>
    /// <param name="registered">The registered definitions in the event store.</param>
    /// <returns>The first other read model owning the replay name, or null if none does.</returns>
    public static ReadModelDefinition? OwnerOfReplayName(string container, ReadModelIdentifier readModel, IEnumerable<ReadModelDefinition> registered)
    {
        var replay = ReplayFor(container);
        return registered.FirstOrDefault(definition =>
            definition.Identifier != readModel && StringComparer.OrdinalIgnoreCase.Equals(definition.ContainerName.Value, replay));
    }

    /// <summary>Finds the first replay name that overlaps another container or one of its replay names.</summary>
    /// <param name="container">The container being replayed.</param>
    /// <param name="other">The other live container.</param>
    /// <returns>The overlapping name, or null if the containers are shared or the names do not overlap.</returns>
    public static string? SharedName(string container, string other)
    {
        if (StringComparer.OrdinalIgnoreCase.Equals(container, other)) return null;

        var otherNames = new[] { other, ReplayFor(other), PromotingFor(other) };
        var replay = ReplayFor(container);
        if (otherNames.Contains(replay, StringComparer.OrdinalIgnoreCase)) return replay;

        var promoting = PromotingFor(container);
        return otherNames.Contains(promoting, StringComparer.OrdinalIgnoreCase) ? promoting : null;
    }
}
