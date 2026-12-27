// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Projections.Engine.Pipelines;

/// <summary>
/// Carries the failed writes a projection already received from the sink before handling threw.
/// </summary>
/// <param name="cause">The original exception from handling the event.</param>
/// <param name="failedPartitions">The failed writes collected while handling the event.</param>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1064:Exceptions should be public", Justification = "Internal projection control flow, unwrapped by the subscriber, not a public exception contract.")]
internal sealed class ProjectionHandlingException(Exception cause, IReadOnlyList<FailedPartition> failedPartitions)
    : Exception(cause.Message, cause)
{
    /// <summary>
    /// Gets the original exception from handling the event.
    /// </summary>
    internal Exception Cause => InnerException!;

    /// <summary>
    /// Gets the failed writes collected while handling the event.
    /// </summary>
    internal IReadOnlyList<FailedPartition> FailedPartitions { get; } = failedPartitions;
}
