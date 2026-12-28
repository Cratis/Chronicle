// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sinks;

/// <summary>
/// Describes whether a write is protected by a claim.
/// </summary>
public enum SinkClaimOutcome
{
    /// <summary>The write followed the ordinary sink path without recording a claim.</summary>
    NotStored = 0,

    /// <summary>The write and its claim were stored together.</summary>
    Stored = 1,

    /// <summary>A previous delivery stored the claim, so this delivery did not repeat the write.</summary>
    AlreadyClaimed = 2
}
