// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.ReadModels;

/// <summary>
/// Validates ownership of derived replay container names against registered read models.
/// </summary>
internal static class ReplayContainerCollisions
{
    /// <summary>
    /// Refuses newly introduced overlaps and reports existing overlaps involving the incoming definitions.
    /// </summary>
    /// <param name="incoming">The definitions being registered or updated.</param>
    /// <param name="registered">The definitions in manager state.</param>
    /// <param name="allowContainerChange">Whether this is an explicit update of a registered definition.</param>
    /// <returns>The existing overlaps to report.</returns>
    internal static IReadOnlyList<(ReadModelDefinition ReadModel, ReadModelDefinition Other, string Collection)> EnsureNoneIntroduced(
        IEnumerable<ReadModelDefinition> incoming,
        IEnumerable<ReadModelDefinition> registered,
        bool allowContainerChange)
    {
        var requested = incoming.Select(definition => definition.Identifier).ToHashSet();
        var storedContainers = new Dictionary<ReadModelIdentifier, ReadModelContainerName>();
        var names = new NameIndex();

        // This is the only pass over grain state for collision validation. The overlay and the
        // collision checks below use the incoming batch and hash lookups, never storage or a full scan per definition.
        foreach (var definition in registered)
        {
            if (requested.Contains(definition.Identifier)) storedContainers.Add(definition.Identifier, definition.ContainerName);
            else names.Add(definition);
        }

        var overlay = Overlay(incoming, storedContainers, allowContainerChange);
        foreach (var definition in overlay.Values) names.Add(definition);

        foreach (var definition in overlay.Values.Where(definition => !IsUnchanged(definition, storedContainers)))
        {
            EnsureCanIntroduce(definition, names);
        }

        return ExistingFor(overlay.Values, names, requested).ToArray();
    }

    /// <summary>
    /// Finds already registered definitions with overlapping replay containers.
    /// </summary>
    /// <param name="registered">The definitions in manager state.</param>
    /// <returns>The existing overlaps to report.</returns>
    internal static IEnumerable<(ReadModelDefinition ReadModel, ReadModelDefinition Other, string Collection)> FindExisting(IEnumerable<ReadModelDefinition> registered)
    {
        var names = new NameIndex();
        foreach (var definition in registered)
        {
            foreach (var (other, collection) in names.CollisionsFor(definition))
            {
                yield return (definition, other, collection);
            }
            names.Add(definition);
        }
    }

    static Dictionary<ReadModelIdentifier, ReadModelDefinition> Overlay(
        IEnumerable<ReadModelDefinition> incoming,
        Dictionary<ReadModelIdentifier, ReadModelContainerName> storedContainers,
        bool allowContainerChange)
    {
        var overlay = new Dictionary<ReadModelIdentifier, ReadModelDefinition>();
        foreach (var definition in incoming)
        {
            var identifier = definition.Identifier;
            var previous = overlay.TryGetValue(identifier, out var earlier) ? earlier.ContainerName : storedContainers.GetValueOrDefault(identifier);
            if (allowContainerChange)
            {
                EnsureCanUpdate(definition, previous);
            }
            else
            {
                EnsureUnchangedContainer(definition, previous);
            }

            overlay[identifier] = definition;
        }
        return overlay;
    }

    static void EnsureCanUpdate(ReadModelDefinition definition, ReadModelContainerName? previous)
    {
        if (previous is null) throw new ReadModelNotFound(definition.Identifier);
        definition.ContainerName.EnsureValid(definition.Identifier);
    }

    static void EnsureCanIntroduce(ReadModelDefinition definition, NameIndex names)
    {
        if (ReplayContainerNames.HasReservedPrefix(definition.ContainerName.Value))
        {
            throw new ReadModelContainerReservedForReplay(definition.Identifier, definition.ContainerName);
        }

        if (names.CollisionsFor(definition).FirstOrDefault() is { Other: { } other })
        {
            throw new ReadModelContainerReservedForReplay(definition.Identifier, definition.ContainerName, other.Identifier, other.ContainerName);
        }
    }

    static void EnsureUnchangedContainer(ReadModelDefinition definition, ReadModelContainerName? previous)
    {
        if (previous is not null && !string.Equals(previous.Value, definition.ContainerName.Value, StringComparison.Ordinal))
        {
            throw new ReadModelContainerChangeRequiresExplicitUpdate(definition.Identifier, previous, definition.ContainerName);
        }
    }

    static bool IsUnchanged(ReadModelDefinition definition, Dictionary<ReadModelIdentifier, ReadModelContainerName> storedContainers) =>
        storedContainers.TryGetValue(definition.Identifier, out var stored) && string.Equals(stored.Value, definition.ContainerName.Value, StringComparison.Ordinal);

    static IEnumerable<(ReadModelDefinition ReadModel, ReadModelDefinition Other, string Collection)> ExistingFor(
        IEnumerable<ReadModelDefinition> incoming,
        NameIndex names,
        HashSet<ReadModelIdentifier> requested)
    {
        // Any introduced definition in a colliding pair has already been refused. Skip the reverse
        // orientation only when both definitions are present in the batch.
        foreach (var definition in incoming)
        {
            foreach (var (other, collection) in names.CollisionsFor(definition))
            {
                if (!requested.Contains(other.Identifier) || string.CompareOrdinal(definition.Identifier.Value, other.Identifier.Value) < 0)
                {
                    yield return (definition, other, collection);
                }
            }
        }
    }

    sealed class NameIndex
    {
        /// <summary>
        /// Groups by live container within each name, so models sharing a container can be skipped in constant time.
        /// </summary>
        readonly Dictionary<string, Dictionary<string, List<ReadModelDefinition>>> _owners = new(StringComparer.OrdinalIgnoreCase);

        internal void Add(ReadModelDefinition definition)
        {
            var container = definition.ContainerName.Value;
            foreach (var name in NamesFor(container))
            {
                if (!_owners.TryGetValue(name, out var containers))
                {
                    containers = new(StringComparer.OrdinalIgnoreCase);
                    _owners.Add(name, containers);
                }
                if (!containers.TryGetValue(container, out var definitions))
                {
                    definitions = [];
                    containers.Add(container, definitions);
                }
                definitions.Add(definition);
            }
        }

        internal IEnumerable<(ReadModelDefinition Other, string Collection)> CollisionsFor(ReadModelDefinition definition)
        {
            var container = definition.ContainerName.Value;
            foreach (var name in NamesFor(container))
            {
                foreach (var owner in OtherOwners(name, container)) yield return (owner, name);
            }
        }

        static string[] NamesFor(string container) => [container, ReplayContainerNames.ReplayFor(container), ReplayContainerNames.PromotingFor(container)];

        IEnumerable<ReadModelDefinition> OtherOwners(string name, string container) =>
            _owners.TryGetValue(name, out var containers)
                ? containers.Where(entry => !StringComparer.OrdinalIgnoreCase.Equals(entry.Key, container)).SelectMany(entry => entry.Value)
                : [];
    }
}
