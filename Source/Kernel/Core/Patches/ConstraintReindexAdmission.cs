// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Events.Constraints;
using Cratis.Monads;

namespace Cratis.Chronicle.Patches;

/// <summary>
/// Requests constraint reindex jobs through <see cref="IConstraintReindexAdmission"/>.
/// </summary>
public static class ConstraintReindexAdmission
{
    /// <summary>
    /// Requests a constraint reindex, unless jobs already cover the requested constraints on the same event sequence.
    /// </summary>
    /// <param name="grainFactory">The <see cref="IGrainFactory"/>.</param>
    /// <param name="eventStore">The <see cref="EventStoreName"/>.</param>
    /// <param name="namespace">The <see cref="EventStoreNamespaceName"/>.</param>
    /// <param name="request">The constraint reindex request.</param>
    /// <returns>The reused or newly started job identifier, or the reason admission was refused.</returns>
    /// <remarks>
    /// With two concurrent rebuilds of one constraint, the first to finish reopens appends while the second is still rebuilding.
    /// A finished job may predate this kernel. A stopped or removing job cannot finish the reindex, but must not
    /// be resumed or replaced here because it may still be finalizing an earlier execution.
    /// </remarks>
    public static Task<Result<JobId, string>> StartReindexUnlessCovered(
        this IGrainFactory grainFactory,
        EventStoreName eventStore,
        EventStoreNamespaceName @namespace,
        ReindexConstraintsRequest request) =>
        grainFactory.GetGrain<IConstraintReindexAdmission>(new EventSequenceKey(request.EventSequenceId, eventStore, @namespace)).Request(request);
}
