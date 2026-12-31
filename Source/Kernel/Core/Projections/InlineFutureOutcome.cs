// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections;

/// <summary>
/// Defines what is known about the event of a future that holds its content.
/// </summary>
internal enum InlineFutureOutcome
{
    /// <summary>
    /// The event was redacted, so the content the future holds must go too.
    /// </summary>
    Redacted = 0,

    /// <summary>
    /// The event is in the sequence, so a reference can replace the content.
    /// </summary>
    Verified = 1,

    /// <summary>
    /// The event could not be found again, and the subject it belongs to is confirmed as erased.
    /// </summary>
    Erased = 2,

    /// <summary>
    /// The event could not be found again, and no erasure is recorded.
    /// </summary>
    Unverified = 3,

    /// <summary>
    /// A redaction is stored where the event would be, and it does not tell which event it replaced. The content must go, but the future stays parked.
    /// </summary>
    PossiblyRedacted = 4
}
