// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Benchmarks.Storage.ShapeLoad.Explain;

/// <summary>Ordered index definitions used to prove restoration.</summary>
/// <param name="Definitions">Definitions ordered by relation and name.</param>
internal sealed record IndexSnapshot(IReadOnlyList<IndexDefinition> Definitions)
{
    /// <summary>Compares canonical definitions and availability.</summary>
    /// <param name="other">The other snapshot.</param>
    /// <returns>True if every index matches.</returns>
    internal bool Matches(IndexSnapshot other) => Definitions.SequenceEqual(other.Definitions);

    /// <summary>Checks whether the fixture can temporarily make an index unavailable.</summary>
    /// <param name="index">The proposed index to toggle.</param>
    /// <returns>The blocker, if any.</returns>
    internal string? RemovalBlocker(CandidateIndex index)
    {
        var definition = Definitions.SingleOrDefault(item => item.Table == index.Table && item.Name == index.Name);
        if (definition is null) return $"Index {index.Name} is absent in this fixture.";
        return definition.Unavailable || definition.Protected ? $"Index {index.Name} is already unavailable or protects a key." : null;
    }
}
