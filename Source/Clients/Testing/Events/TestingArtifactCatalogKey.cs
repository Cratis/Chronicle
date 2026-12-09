// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Serialization;

namespace Cratis.Chronicle.Testing.Events;

/// <summary>
/// Identifies the equivalent catalogs whose application metadata can be shared between testing event stores.
/// </summary>
/// <remarks>
/// The key holds the content of the catalogs rather than the identity of the provider, so a provider that changes
/// later gets a new entry instead of stale metadata.
/// </remarks>
internal sealed class TestingArtifactCatalogKey : IEquatable<TestingArtifactCatalogKey>
{
    readonly Type _namingPolicy;
    readonly Type[][] _catalogs;
    readonly int _hash;

    /// <summary>
    /// Initializes a new instance of the <see cref="TestingArtifactCatalogKey"/> class.
    /// </summary>
    /// <param name="namingPolicy">The naming policy.</param>
    /// <param name="artifacts">The artifacts the metadata is discovered from.</param>
    internal TestingArtifactCatalogKey(INamingPolicy namingPolicy, IClientArtifactsProvider artifacts)
    {
        _namingPolicy = namingPolicy.GetType();
        _catalogs =
        [
            [.. artifacts.EventTypes],
            [.. artifacts.ModelBoundProjections],
            [.. artifacts.EventTypeMigrators],
            [.. artifacts.EventSources],
            [.. artifacts.Projections],
            [.. artifacts.Reducers],
            [.. artifacts.UniqueConstraints],
            [.. artifacts.UniqueEventTypeConstraints],
            [.. artifacts.RemoveConstraintEventTypes],
            [.. artifacts.ClosesStreamEventTypes],
            [.. artifacts.ComplianceForTypesProviders],
            [.. artifacts.ComplianceForPropertiesProviders],
            [.. artifacts.SecurityForTypesProviders],
            [.. artifacts.SecurityForPropertiesProviders]
        ];

        var hash = default(HashCode);
        hash.Add(_namingPolicy);
        foreach (var catalog in _catalogs)
        {
            hash.Add(catalog.Length);
            foreach (var type in catalog)
            {
                hash.Add(type);
            }
        }

        _hash = hash.ToHashCode();
    }

    /// <inheritdoc/>
    public bool Equals(TestingArtifactCatalogKey? other) =>
        other is not null &&
        _hash == other._hash &&
        _namingPolicy == other._namingPolicy &&
        _catalogs.Zip(other._catalogs).All(pair => pair.First.SequenceEqual(pair.Second));

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is TestingArtifactCatalogKey other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => _hash;
}
