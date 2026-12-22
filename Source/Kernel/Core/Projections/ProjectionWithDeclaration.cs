// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.Projections;

/// <summary>
/// Represents a projection with its projection declaration language representation.
/// </summary>
/// <param name="Identifier">The projection identifier.</param>
/// <param name="ContainerName">The container name of the read model the projection projects to.</param>
/// <param name="Declaration">The projection definition as projection declaration language; empty when it is unavailable.</param>
/// <param name="DeclarationUnavailableReason">Why the projection cannot be shown as projection declaration language, or null when it can.</param>
[GenerateSerializer]
[Alias("Cratis.Chronicle.Projections.ProjectionWithDeclaration")]
public record ProjectionWithDeclaration([Id(0)] ProjectionId Identifier, [Id(1)] ReadModelContainerName ContainerName, [Id(2)] ProjectionDeclaration Declaration, [Id(3)] string? DeclarationUnavailableReason = null);
