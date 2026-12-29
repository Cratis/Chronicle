// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events.Constraints;

namespace Cratis.Chronicle.Events.Constraints;

/// <summary>
/// Represents the job that rebuilds the requested definition of a constraint.
/// </summary>
/// <param name="Name">The <see cref="ConstraintName"/>.</param>
/// <param name="JobId">The identifier of the job that was started or reused for it.</param>
[GenerateSerializer]
[Alias("Cratis.Chronicle.Events.Constraints.ConstraintReindexJob")]
public record ConstraintReindexJob([Id(0)] ConstraintName Name, [Id(1)] JobId JobId);
