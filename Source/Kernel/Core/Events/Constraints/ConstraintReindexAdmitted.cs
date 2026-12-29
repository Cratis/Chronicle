// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;

namespace Cratis.Chronicle.Events.Constraints;

/// <summary>
/// Represents what became of every constraint of an admitted reindex request.
/// </summary>
/// <param name="JobId">The started, reused or blocking job identifier, or null when every constraint was refused.</param>
/// <param name="Waiting">The constraints that no stored job is certain to rebuild. Every other requested constraint has one.</param>
/// <param name="Jobs">
/// The job of every constraint a job was started or reused for, also when that job has not finished preparing.
/// A waiting constraint without a job here is held by a job that does not rebuild the requested definition.
/// </param>
/// <param name="Refusal">Why a constraint was refused, or null when none was. Refused constraints are also waiting.</param>
/// <remarks>
/// The admission grain remembers waiting constraints in memory only, so whoever must not lose the reindex has to ask again.
/// </remarks>
[GenerateSerializer]
[Alias("Cratis.Chronicle.Events.Constraints.ConstraintReindexAdmitted")]
public record ConstraintReindexAdmitted(
    [Id(0)] JobId? JobId,
    [Id(1)] IReadOnlyCollection<ConstraintReindexWaiting> Waiting,
    [Id(2)] IReadOnlyCollection<ConstraintReindexJob> Jobs,
    [Id(3)] string? Refusal = null);
