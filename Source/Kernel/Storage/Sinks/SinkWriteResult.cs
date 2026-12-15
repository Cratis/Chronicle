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
    /// Gets the result when the stored watermark prevented a write made with <see cref="SinkWriteMode.OnlyWhenAdvancingWatermark"/>.
    /// </summary>
    public static SinkWriteResult Superseded { get; } = new([], true);

    /// <summary>
    /// Creates a result for a write that was not reported as superseded.
    /// </summary>
    /// <param name="failedPartitions">Partitions whose writes failed.</param>
    /// <returns>The write result.</returns>
    public static SinkWriteResult Applied(IEnumerable<FailedPartition> failedPartitions) => new(failedPartitions, false);
}
