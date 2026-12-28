// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Contracts.ReadModelExplorer;

/// <summary>Literal, version-stable snapshot query refusal codes carried in result envelopes.</summary>
public static class ReadModelSnapshotErrorCodes
{
    /// <summary>The requested snapshot range is inverted.</summary>
    public const string RangeInvalid = "ReadModelSnapshotRangeInvalid";

    /// <summary>The requested page size is not positive.</summary>
    public const string LimitInvalid = "ReadModelSnapshotLimitInvalid";

    /// <summary>The continuation token is malformed or does not match the request.</summary>
    public const string ContinuationInvalid = "ReadModelSnapshotContinuationInvalid";

    /// <summary>The snapshot history can no longer be continued from the token.</summary>
    public const string ContinuationStale = "ReadModelSnapshotContinuationStale";
}
