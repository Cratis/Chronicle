// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;

namespace Cratis.Chronicle.Projections.Engine.DeclarationLanguage;

/// <summary>
/// The exception that is thrown when a projection definition uses a setting the projection declaration language cannot express.
/// </summary>
/// <param name="projection">The <see cref="ProjectionId"/> of the projection.</param>
/// <param name="setting">The name of the setting that cannot be expressed.</param>
public class UnexpressibleProjectionDefinition(ProjectionId projection, string setting)
    : Exception($"Projection '{projection}' uses '{setting}', which the projection declaration language cannot express. Generating a declaration would silently drop it, so it is rejected.")
{
    /// <summary>
    /// Gets a short reason, without the projection, for why no declaration can be generated.
    /// </summary>
    public string Reason { get; } = $"uses '{setting}', which the projection declaration language cannot express";
}
