// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using Cratis.Chronicle.Schemas;
using Cratis.Serialization;
using Cratis.Types;

namespace Cratis.Chronicle.Testing.Events;

/// <summary>
/// Shares structural schema generation for equivalent metadata provider catalogs.
/// </summary>
internal static class SchemaGeneratorsForTesting
{
    static readonly ConditionalWeakTable<ITypes, ConcurrentDictionary<CacheKey, Lazy<JsonSchemaGenerator>>> _generatorsByUniverse = [];

    /// <summary>
    /// Gets or creates a generator for the naming policy and metadata provider catalogs.
    /// </summary>
    /// <param name="universe">The discovery snapshot used to identify polymorphic types.</param>
    /// <param name="namingPolicy">The schema naming policy.</param>
    /// <param name="artifacts">The metadata provider catalogs.</param>
    /// <param name="create">The generator factory.</param>
    /// <returns>The shared schema generator.</returns>
    internal static JsonSchemaGenerator GetOrCreate(ITypes universe, INamingPolicy namingPolicy, IClientArtifactsProvider artifacts, Func<JsonSchemaGenerator> create)
    {
        var generators = _generatorsByUniverse.GetOrCreateValue(universe);
        var key = new CacheKey(namingPolicy.GetType(), artifacts);
        var generator = generators.GetOrAdd(key, static (_, factory) => new Lazy<JsonSchemaGenerator>(factory), create);
        try
        {
            return generator.Value;
        }
        catch
        {
            generators.TryRemove(new KeyValuePair<CacheKey, Lazy<JsonSchemaGenerator>>(key, generator));
            throw;
        }
    }

    sealed class CacheKey(Type namingPolicy, IClientArtifactsProvider artifacts) : IEquatable<CacheKey>
    {
        readonly Type _namingPolicy = namingPolicy;
        readonly Type[][] _providers =
        [
            artifacts.ComplianceForTypesProviders.ToArray(),
            artifacts.ComplianceForPropertiesProviders.ToArray(),
            artifacts.SecurityForTypesProviders.ToArray(),
            artifacts.SecurityForPropertiesProviders.ToArray()
        ];

        public bool Equals(CacheKey? other) => other is not null && _namingPolicy == other._namingPolicy &&
            _providers.Zip(other._providers).All(pair => pair.First.SequenceEqual(pair.Second));

        public override bool Equals(object? obj) => obj is CacheKey other && Equals(other);

        public override int GetHashCode()
        {
            var hash = default(HashCode);
            hash.Add(_namingPolicy);
            foreach (var providers in _providers)
            {
                hash.Add(providers.Length);
                foreach (var provider in providers)
                {
                    hash.Add(provider);
                }
            }
            return hash.ToHashCode();
        }
    }
}
