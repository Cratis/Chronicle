// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Serialization;
using Cratis.Chronicle.Jobs;

namespace Cratis.Chronicle.Chaos;

/// <summary>
/// A job's identity, status and step progress at the time of collection.
/// </summary>
/// <param name="Id">The job identifier.</param>
/// <param name="Status">The job status.</param>
/// <param name="Progress">The reported job progress.</param>
internal sealed record JobValue(Guid Id, [property: JsonConverter(typeof(JsonStringEnumConverter<JobStatus>))] JobStatus Status, JobProgress Progress)
{
    /// <summary>
    /// Gets whether this job can still make progress, including jobs that can be resumed.
    /// </summary>
    public bool IsOutstanding => Status is not (JobStatus.CompletedSuccessfully or JobStatus.CompletedWithFailures or JobStatus.Failed);
}
