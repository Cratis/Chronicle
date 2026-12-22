// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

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
}
