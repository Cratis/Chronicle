// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Projections;

namespace Cratis.Chronicle.Storage.Sinks;

/// <summary>
/// Represents a failed partition in a bulk operation.
/// </summary>
/// <param name="EventSourceId">The event source identifier for the failed partition.</param>
/// <param name="EventSequenceNumber">The sequence number of the first event that failed.</param>
[GenerateSerializer]
[Alias("Cratis.Chronicle.Storage.Sinks.FailedPartition")]
public record FailedPartition([Id(0)] Key EventSourceId, [Id(1)] EventSequenceNumber EventSequenceNumber)
{
    /// <summary>
    /// Gets why the partition failed, as reported by the underlying store, or empty when the store gave no reason.
    /// </summary>
    /// <remarks>
    /// Carries error codes and the store's own error message only - never the content of the document being written,
    /// which can hold personal data.
    /// </remarks>
    [Id(2)]
    public string Reason { get; init; } = string.Empty;

    /// <summary>
    /// Gets a value indicating whether the store could not say whether the partition's writes were applied.
    /// </summary>
    /// <remarks>
    /// An ordinary write failure is known not to have been applied, and is retried from the event that failed. When the
    /// outcome is unknown - the write raised an error other than a per-document write failure, or a deadline cut it
    /// short - some of the partition's writes may have been applied and others lost, so progress past them cannot be
    /// trusted.
    /// </remarks>
    [Id(3)]
    public bool OutcomeUnknown { get; init; }

    /// <summary>
    /// Gets whether the event was refused for a failure reported elsewhere or belonging to another partition.
    /// The refusal does not represent a failed attempt of its own.
    /// </summary>
    [Id(4)]
    public bool IsRefusalOnly { get; init; }

    /// <summary>Gets the projection or reducer that owns the failure, if the write named an event.</summary>
    [Id(5)]
    public ProjectionId? Owner { get; init; }
}
