// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Properties;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Projections.Engine;

/// <summary>
/// Extension methods for substituted <see cref="IProjection"/>.
/// </summary>
public static class ProjectionSubstitutes
{
    /// <summary>
    /// Makes a substituted projection release a stored event as it is, the way a projection whose generation records no
    /// defaults does. A spec that is about the release configures <see cref="IProjection.ReleaseEvent"/> itself afterwards.
    /// </summary>
    /// <param name="projection">The substituted <see cref="IProjection"/>.</param>
    /// <returns>The same projection, for chaining.</returns>
    public static IProjection ReleasingEventsAsStored(this IProjection projection)
    {
        projection.ReleaseEvent(Arg.Any<EventType>(), Arg.Any<AppendedEvent>()).Returns(call => call.ArgAt<AppendedEvent>(1));
        return projection;
    }

    /// <summary>
    /// Gives a substituted child projection a real key resolver, so a stored event can be asked for its child key. The key is
    /// the identifying property of the event, or its event source identifier when the event does not have the property.
    /// </summary>
    /// <param name="child">The substituted child <see cref="IProjection"/>.</param>
    /// <param name="identifiedByProperty">The property identifying the child.</param>
    /// <returns>The same projection, for chaining.</returns>
    public static IProjection ResolvingChildKeysFrom(this IProjection child, PropertyPath identifiedByProperty)
    {
        var resolvers = new KeyResolvers(NullLogger<KeyResolvers>.Instance);
        var resolver = resolvers.FromParentHierarchy(
            child,
            resolvers.FromEventValueProvider(@event => identifiedByProperty.GetValue(@event.Content, ArrayIndexers.NoIndexers) ?? @event.Context.EventSourceId.Value),
            resolvers.FromEventSourceId,
            identifiedByProperty);
        child.HasParent.Returns(true);
        child.HasKeyResolverFor(Arg.Any<EventType>()).Returns(true);
        child.GetKeyResolverFor(Arg.Any<EventType>()).Returns(resolver);
        return child;
    }
}
