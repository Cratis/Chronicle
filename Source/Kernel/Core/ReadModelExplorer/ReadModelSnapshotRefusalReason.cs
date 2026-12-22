// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.ReadModelExplorer;

/// <summary>The reasons a bounded snapshot query can be refused.</summary>
public enum ReadModelSnapshotRefusalReason
{
    /// <summary>The beginning of the range is after the end.</summary>
    RangeInvalid = 0,

    /// <summary>The requested page size is not positive.</summary>
    LimitInvalid = 1,

    /// <summary>The token is malformed or does not match the request.</summary>
    ContinuationInvalid = 2,

    /// <summary>The snapshot history has changed since the token was issued.</summary>
    ContinuationStale = 3
}
