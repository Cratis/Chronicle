// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;

namespace Cratis.Chronicle.Events.Constraints;

/// <summary>
/// Represents what to do with each constraint of a reindex request.
/// </summary>
/// <param name="ToStart">Changes no job holds.</param>
/// <param name="Reused">Jobs already rebuilding a requested constraint with the same revision.</param>
/// <param name="Deferred">Changes held by a running job with another revision, with that job.</param>
/// <param name="Refused">Changes held only by a job that cannot finish, with that job.</param>
internal record ConstraintReindexAdmissionOutcome(
    List<ConstraintDefinitionChange> ToStart,
    List<JobId> Reused,
    List<(ConstraintDefinitionChange Change, JobState Blocker)> Deferred,
    List<(ConstraintDefinitionChange Change, JobState Blocker)> Refused);
