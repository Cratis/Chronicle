// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;

namespace Cratis.Chronicle.Observation.Jobs;

/// <summary>
/// The exception that is thrown when an interrupted replay was failed because none of its steps ever started, so that a new job can start it again.
/// </summary>
/// <param name="jobId">The interrupted job.</param>
public class InterruptedReplayMustStartAgain(JobId jobId)
    : Exception($"Replay job '{jobId}' was interrupted before any step started. The observer can start a new replay.");
