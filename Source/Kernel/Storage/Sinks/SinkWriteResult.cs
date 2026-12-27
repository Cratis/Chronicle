// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sinks;

/// <summary>
/// The outcome of applying a changeset to a read model.
/// </summary>
/// <param name="FailedPartitions">Partitions whose writes failed, including failures from previously buffered writes.</param>
/// <param name="IsSuperseded">Whether the watermark guard prevented the write to the instance.</param>
/// <remarks>
/// An applied result does not imply every write was confirmed. A guard rejection only decided during
/// execution of a MongoDB buffered bulk write is still reported as applied.
/// </remarks>
public record SinkWriteResult(IEnumerable<FailedPartition> FailedPartitions, bool IsSuperseded)
{
    /// <summary>
    /// Gets a value indicating whether the sink refused the event, so nothing of the changeset was written and the event has to be handled again.
    /// </summary>
    public bool IsRefused { get; init; }

    /// <summary>
    /// Gets the result when the stored watermark prevented a write made with <see cref="SinkWriteMode.OnlyWhenAdvancingWatermark"/>.
    /// </summary>
    public static SinkWriteResult Superseded { get; } = new([], true);

    /// <summary>
    /// Creates a result for a write that was not reported as superseded.
    /// </summary>
    /// <param name="failedPartitions">Partitions whose writes failed.</param>
    /// <returns>The write result.</returns>
    public static SinkWriteResult Applied(IEnumerable<FailedPartition> failedPartitions) => new(failedPartitions, false);

    /// <summary>
    /// Creates a result for a write that was refused because an earlier queued write was rejected.
    /// </summary>
    /// <param name="failedPartitions">Failures of other writes. The event's own failure is given by <see cref="SinkEvent.End"/>, so it is reported once.</param>
    /// <returns>The write result.</returns>
    public static SinkWriteResult Refused(IEnumerable<FailedPartition> failedPartitions) => new(failedPartitions, false) { IsRefused = true };
}
