// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Text.Json;
using Cratis.Choreography.Jobs;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Observation.Jobs.for_CatchUpObserverPartition;

/// <summary>
/// A testable subclass of <see cref="CatchUpObserverPartition"/> that prepares no steps, so the job completes as soon as it starts.
/// </summary>
/// <param name="jsonSerializerOptions">The serializer options used for JSON serialization.</param>
/// <param name="logger">The logger.</param>
public class TestableCatchUpObserverPartition(JsonSerializerOptions jsonSerializerOptions, ILogger<CatchUpObserverPartition> logger)
    : CatchUpObserverPartition(jsonSerializerOptions, logger), IGrainType
{
    /// <inheritdoc/>
    public Type GrainType => typeof(ICatchUpObserverPartition);

    /// <inheritdoc/>
    protected override Task<IImmutableList<JobStepDetails>> PrepareSteps(CatchUpObserverPartitionRequest request) =>
        Task.FromResult<IImmutableList<JobStepDetails>>(ImmutableList<JobStepDetails>.Empty);
}
