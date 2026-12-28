// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Projections;

namespace Cratis.Chronicle.Storage.Projections;

/// <summary>
/// The exception that is thrown when the content of a stored projection future would be replaced by a reference that does not name its event sequence.
/// </summary>
/// <remarks>
/// Nothing was written. The event could not be read again from such a reference, so its content would be lost.
/// </remarks>
/// <param name="projectionId">The projection the future belongs to.</param>
/// <param name="futureId">The future that was left as it was.</param>
public class ProjectionFutureReferenceHasNoEventSequence(ProjectionId projectionId, ProjectionFutureId futureId)
    : Exception($"The future '{futureId}' of projection '{projectionId}' cannot be replaced by a reference without an event sequence")
{
    /// <summary>
    /// Throws when a reference does not name the event sequence its event is read from.
    /// </summary>
    /// <param name="projectionId">The projection the future belongs to.</param>
    /// <param name="reference">The reference to check.</param>
    /// <exception cref="ProjectionFutureReferenceHasNoEventSequence">The exception that is thrown when the event sequence is missing.</exception>
    public static void ThrowIfMissing(ProjectionId projectionId, ProjectionFuture reference)
    {
        if (string.IsNullOrWhiteSpace(reference.EventSequenceId?.Value) || reference.EventSequenceId == EventSequenceId.Unspecified)
        {
            throw new ProjectionFutureReferenceHasNoEventSequence(projectionId, reference.Id);
        }
    }
}
