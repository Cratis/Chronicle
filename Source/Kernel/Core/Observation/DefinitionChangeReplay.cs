// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;

namespace Cratis.Chronicle.Observation;

/// <summary>
/// Represents the result of asking an observer to replay for a definition change.
/// </summary>
/// <param name="Outcome">The <see cref="DefinitionChangeReplayOutcome"/>.</param>
/// <param name="JobId">The replay job; <see cref="JobId.NotSet"/> unless the replay was started or already running.</param>
/// <param name="ChangeId">The identity of the definition change the request was for.</param>
[GenerateSerializer]
[Alias("Cratis.Chronicle.Observation.DefinitionChangeReplay")]
public record DefinitionChangeReplay(
    [Id(0)] DefinitionChangeReplayOutcome Outcome,
    [Id(1)] JobId JobId,
    [Id(2)] string ChangeId);
