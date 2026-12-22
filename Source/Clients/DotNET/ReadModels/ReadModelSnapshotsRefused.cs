// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.ReadModels;

/// <summary>Thrown when the kernel refuses a bounded snapshot request.</summary>
/// <param name="reason">The refusal reason.</param>
/// <param name="readModelType">The read model type.</param>
public class ReadModelSnapshotsRefused(ReadModelSnapshotRefusalReason reason, Type readModelType)
    : Exception($"The bounded snapshot query for '{readModelType}' was refused: {reason}.")
{
    /// <summary>Gets the refusal reason.</summary>
    public ReadModelSnapshotRefusalReason Reason { get; } = reason;

    /// <summary>Gets the refused model type.</summary>
    public Type ReadModelType { get; } = readModelType;
}
