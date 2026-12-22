// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.ReadModelExplorer;

namespace Cratis.Chronicle.ReadModelExplorer;

/// <summary>A bounded snapshot query was refused.</summary>
/// <param name="reason">The reason for the refusal.</param>
/// <param name="detail">The detail of the refusal.</param>
public sealed class ReadModelSnapshotsRefused(ReadModelSnapshotRefusalReason reason, string detail) : Exception(detail)
{
    /// <summary>Gets the reason for the refusal.</summary>
    public ReadModelSnapshotRefusalReason Reason { get; } = reason;

    /// <summary>Gets the version-stable query error code.</summary>
    /// <exception cref="InvalidOperationException">The reason is not a recognized snapshot refusal.</exception>
    public string Code => Reason switch
    {
        ReadModelSnapshotRefusalReason.RangeInvalid => ReadModelSnapshotErrorCodes.RangeInvalid,
        ReadModelSnapshotRefusalReason.LimitInvalid => ReadModelSnapshotErrorCodes.LimitInvalid,
        ReadModelSnapshotRefusalReason.ContinuationInvalid => ReadModelSnapshotErrorCodes.ContinuationInvalid,
        ReadModelSnapshotRefusalReason.ContinuationStale => ReadModelSnapshotErrorCodes.ContinuationStale,
        _ => throw new InvalidOperationException("Unknown snapshot refusal reason.")
    };
}
