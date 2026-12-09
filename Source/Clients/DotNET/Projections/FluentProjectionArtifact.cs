// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections;

/// <summary>
/// Describes a fluent projection without activating it or running its definition.
/// </summary>
/// <param name="ProjectionType">The type to activate.</param>
/// <param name="ReadModelType">The read model it projects to.</param>
internal sealed record FluentProjectionArtifact(Type ProjectionType, Type ReadModelType)
{
    /// <summary>
    /// Discovers the read model type for a declared fluent projection.
    /// </summary>
    /// <param name="projectionType">The declared projection type.</param>
    /// <returns>The fluent projection artifact.</returns>
    internal static FluentProjectionArtifact Discover(Type projectionType) =>
        new(projectionType, projectionType.GetInterface(typeof(IProjectionFor<>).Name)!.GetGenericArguments()[0]);
}
