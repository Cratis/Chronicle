// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;

namespace Cratis.Chronicle.Projections;

/// <summary>The materialized definitions and authority for one projection registration.</summary>
/// <param name="Definitions">The submitted definitions.</param>
/// <param name="FullSetOwner">The owner of the full set, if any.</param>
/// <param name="Registrant">The application that submitted the definitions, if known.</param>
/// <param name="Version">The application version, if known.</param>
internal readonly record struct ProjectionRegistrationSubmission(
    IReadOnlyList<ProjectionDefinition> Definitions,
    ProjectionOwner? FullSetOwner,
    string? Registrant,
    string? Version)
{
    /// <summary>Computes the signature of the submitted contents.</summary>
    /// <returns>The signature that identifies equivalent submissions.</returns>
    internal string ComputeSignature() => ProjectionRegistrationSignature.For(Definitions, FullSetOwner, Registrant, Version);
}
