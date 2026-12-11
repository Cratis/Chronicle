// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;

namespace Cratis.Chronicle.Observation.Jobs;

/// <summary>
/// Exception thrown when a replay job finds that a newer replay holds its observer.
/// </summary>
/// <param name="jobId">The replaced job.</param>
public sealed class ReplayJobReplaced(JobId jobId) : Exception($"Replay job {jobId} was replaced by a newer replay");
