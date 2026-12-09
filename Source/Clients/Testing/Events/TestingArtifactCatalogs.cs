// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Registrations;
using Cratis.Serialization;
using Cratis.Types;

namespace Cratis.Chronicle.Testing.Events;

/// <summary>
/// Shares the immutable application metadata of equivalent catalogs between testing event stores.
/// </summary>
internal static class TestingArtifactCatalogs
{
    static readonly ConditionalWeakTable<ITypes, ConcurrentDictionary<TestingArtifactCatalogKey, Lazy<CatalogsByStore>>> _catalogsByUniverse = [];

    /// <summary>
    /// Gets the catalog for equivalent artifact lists scoped to the effective store.
    /// </summary>
    /// <param name="universe">The discovery snapshot the cached schemas are built from.</param>
    /// <param name="namingPolicy">The naming policy.</param>
    /// <param name="eventStoreName">The name of the event store.</param>
    /// <param name="artifacts">The artifact lists.</param>
    /// <returns>The shared catalog.</returns>
    internal static TestingArtifactCatalog GetOrCreate(ITypes universe, INamingPolicy namingPolicy, string eventStoreName, IClientArtifactsProvider artifacts) =>
        _catalogsByUniverse.GetOrCreateValue(universe)
            .GetOrAdd(new TestingArtifactCatalogKey(namingPolicy, artifacts), static (_, provider) => new Lazy<CatalogsByStore>(() => new(provider)), artifacts)
            .Value.Get(eventStoreName);

    sealed class CatalogsByStore
    {
        readonly HashSet<string> _declaredStores;
        readonly TestingArtifactCatalog _undeclared = new();
        readonly ConcurrentDictionary<string, TestingArtifactCatalog> _byName = new(StringComparer.Ordinal);

        internal CatalogsByStore(IClientArtifactsProvider artifacts)
        {
            try
            {
                _declaredStores = artifacts.EventTypes
                    .Select(type => EventTypeDeclarations.ResolveEventStore(type, candidate => candidate.GetEventStoreName()))
                    .OfType<string>()
                    .ToHashSet(StringComparer.Ordinal);
            }
            catch (InvalidExplicitArtifact)
            {
                // A broken generation chain fails discovery itself.
                _declaredStores = new(StringComparer.Ordinal);
            }
        }

        /// <summary>
        /// Gets the store catalog without growing the cache for arbitrary, undeclared scenario store names.
        /// </summary>
        /// <param name="name">The store name.</param>
        /// <returns>The effective store catalog.</returns>
        internal TestingArtifactCatalog Get(string name) => _declaredStores.Contains(name)
            ? _byName.GetOrAdd(name, static _ => new TestingArtifactCatalog())
            : _undeclared;
    }
}
