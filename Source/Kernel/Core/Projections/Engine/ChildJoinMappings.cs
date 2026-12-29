// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections;
using System.Dynamic;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Dynamic;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Projections.Engine;

/// <summary>
/// An ancestor's every-event mappings for a child join that needs the matched parent's state.
/// </summary>
/// <param name="Ancestor">The projection level receiving the mappings.</param>
/// <param name="Child">The projection level that owns the join.</param>
/// <param name="Mappers">The mappings to apply to the ancestor.</param>
/// <param name="Target">Optional join-specific target, used instead of the child's key resolver for the event type.</param>
internal sealed record ChildJoinMappings(
    IProjection Ancestor,
    IProjection Child,
    IReadOnlyList<PropertyMapper<AppendedEvent, ExpandoObject>> Mappers,
    Func<AppendedEvent, ArrayIndexer?>? Target = null)
{
    /// <summary>
    /// Gets the optional join-specific target that can also report a key failure.
    /// </summary>
    internal Func<AppendedEvent, (ArrayIndexer? Target, UnresolvableKey? Failure)>? ResolveTarget { get; init; }

    /// <summary>
    /// Locates the containing ancestor instances of the matched child in a root, once per ancestor.
    /// </summary>
    /// <param name="state">The current root state.</param>
    /// <param name="target">The child join's path and identifier.</param>
    /// <returns>The array indexers for each ancestor to update.</returns>
    internal IEnumerable<ArrayIndexers> FindAncestors(ExpandoObject state, ArrayIndexer target)
    {
        IEnumerable<AncestorMatch> matches = [new(state, [])];
        var offset = 0;
        foreach (var level in AncestorLevels())
        {
            var path = level.ChildrenPropertyPath.Segments.ToArray();
            var relativePath = path[offset..];
            matches = matches.SelectMany(match => FollowAncestor(match, level, relativePath));
            offset = path.Length;
        }

        var childPath = target.ArrayProperty.Segments.Skip(offset).ToArray();
        return matches.Where(match => FollowPath(match.State, childPath).Any(child => MatchesIdentity(child, target)))
            .Select(match => new ArrayIndexers(match.Indexers));
    }

    /// <summary>
    /// Resolves a join's child target, ignoring a key failure.
    /// </summary>
    /// <param name="context">The event's projection context.</param>
    /// <returns>The join target, or null when there is none.</returns>
    internal ArrayIndexer? TargetFor(ProjectionEventContext context) => TargetResultFor(context).Target;

    /// <summary>
    /// Resolves a join's child key from the result already produced while handling the event.
    /// </summary>
    /// <param name="context">The event's projection context.</param>
    /// <returns>The join target or its key failure.</returns>
    internal (ArrayIndexer? Target, UnresolvableKey? Failure) TargetResultFor(ProjectionEventContext context)
    {
        if (ResolveTarget is not null) return ResolveTarget(context.Event);
        if (Target is not null) return (Target(context.Event), null);
        if (!context.TryGetResolvedKey(Child.GetKeyResolverFor(context.EventType), out var result)) return (null, null);

        return result switch
        {
            UnresolvableKey failure => (null, failure),
            ResolvedKey resolved => (resolved.Key.ArrayIndexers.All.LastOrDefault(), null),
            _ => (null, null)
        };
    }

    /// <summary>
    /// Follows the path to an ancestral child and adds its identity to the indexers.
    /// </summary>
    /// <param name="match">The containing instance and indexers already resolved.</param>
    /// <param name="level">The child projection for this ancestor.</param>
    /// <param name="path">The path from the containing instance to the child.</param>
    /// <returns>Matching ancestor instances with their indexers.</returns>
    static IEnumerable<AncestorMatch> FollowAncestor(AncestorMatch match, IProjection level, IPropertyPathSegment[] path)
    {
        foreach (var ancestor in FollowPath(match.State, path))
        {
            if (!ChildIdentity.TryGetValue(ancestor, level.IdentifiedByProperty, out var identity) || identity is null) continue;
            yield return new(ancestor, [.. match.Indexers, new ArrayIndexer(level.ChildrenPropertyPath, level.IdentifiedByProperty, identity)]);
        }
    }

    /// <summary>
    /// Enumerates existing objects at a relative path, including every array item along it.
    /// </summary>
    /// <param name="state">The object where the path starts.</param>
    /// <param name="path">The path to visit.</param>
    /// <returns>The objects at the end of the path.</returns>
    static IEnumerable<ExpandoObject> FollowPath(ExpandoObject state, IPropertyPathSegment[] path)
    {
        IEnumerable<ExpandoObject> items = [state];
        foreach (var segment in path) items = items.SelectMany(item => FollowProperty(item, segment));
        return items;
    }

    /// <summary>
    /// Reads a member without creating anything on the visited object.
    /// </summary>
    /// <param name="state">The containing object.</param>
    /// <param name="segment">The member to read.</param>
    /// <returns>The object or array items held by the member.</returns>
    static IEnumerable<ExpandoObject> FollowProperty(ExpandoObject state, IPropertyPathSegment segment)
    {
        if (!((IDictionary<string, object?>)state).TryGetValue(segment.Value, out var member)) return [];
        if (segment is ArrayProperty) return (member as IEnumerable)?.OfType<ExpandoObject>() ?? [];
        return member is ExpandoObject item ? [item] : [];
    }

    /// <summary>
    /// Tests a child's identity using the same value comparison as child lookup.
    /// </summary>
    /// <param name="child">The child object.</param>
    /// <param name="target">The join target.</param>
    /// <returns>Whether the child matches the target.</returns>
    static bool MatchesIdentity(ExpandoObject child, ArrayIndexer target) =>
        ChildIdentity.TryGetValue(child, target.IdentifierProperty, out var identity) && KeyValueEquality.AreEqual(identity, target.Identifier);

    /// <summary>
    /// Gets the array levels between the root and the ancestor, outermost first.
    /// </summary>
    /// <returns>The ancestral child projections, excluding the root.</returns>
    Stack<IProjection> AncestorLevels()
    {
        var levels = new Stack<IProjection>();
        for (var level = Ancestor; level.HasParent; level = level.Parent!) levels.Push(level);
        return levels;
    }

    /// <summary>
    /// A containing ancestor and the array indexers that reach it from the root.
    /// </summary>
    /// <param name="State">The ancestor's state.</param>
    /// <param name="Indexers">The indexers reaching the ancestor.</param>
    sealed record AncestorMatch(ExpandoObject State, IReadOnlyList<ArrayIndexer> Indexers);
}
