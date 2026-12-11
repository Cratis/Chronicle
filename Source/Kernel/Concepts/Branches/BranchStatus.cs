// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Branches;

/// <summary>
/// Defines the statuses a branch moves through during its lifetime.
/// </summary>
/// <remarks>
/// A branch goes Active → Expiring → Expired → Purged when its lease is not renewed, and ends Merged or Discarded
/// when it is closed on purpose. Rehearsals have no lease and stay Active until they are merged.
/// </remarks>
public enum BranchStatus
{
    /// <summary>
    /// The branch is in use and its lease is not close to running out.
    /// </summary>
    Active = 0,

    /// <summary>
    /// The lease is close to running out; the branch is still writable and this is the warning.
    /// </summary>
    Expiring = 1,

    /// <summary>
    /// The lease ran out. The branch is read-only, and can still be renewed or merged until the grace period ends.
    /// </summary>
    Expired = 2,

    /// <summary>
    /// The branch was merged into main and has ended.
    /// </summary>
    Merged = 3,

    /// <summary>
    /// The branch was discarded on purpose and has ended.
    /// </summary>
    Discarded = 4,

    /// <summary>
    /// The grace period after expiry ran out and the branch's data was removed.
    /// </summary>
    Purged = 5
}
