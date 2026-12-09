// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Observation;

/// <summary>
/// The recorded reason for an observer's quarantine.
/// </summary>
public enum ObserverQuarantineReason
{
    /// <summary>
    /// No quarantine reason was recorded.
    /// </summary>
    None = 0,

    /// <summary>
    /// The persisted cursor was ahead of the confirmed event sequence tail.
    /// </summary>
    CursorAheadOfTail = 1
}
