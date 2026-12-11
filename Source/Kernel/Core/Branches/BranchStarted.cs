// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Branches;

/// <summary>
/// The event that occurs when a branch has been started.
/// </summary>
/// <param name="Name">The <see cref="BranchName"/>.</param>
/// <param name="Id">The <see cref="BranchId"/> supplied by the application.</param>
/// <param name="Origin">The <see cref="BranchOrigin"/> it was forked from.</param>
/// <param name="ForkPoint">The origin's tail sequence number at the time of the fork.</param>
/// <param name="Tags">The tags the application gave it.</param>
/// <param name="LeaseDuration">How long it lives without being renewed.</param>
/// <param name="GracePeriod">How long it stays, read-only, after its lease ran out.</param>
/// <param name="LeaseExpires">When its lease runs out.</param>
[EventType, AllEventStores]
public record BranchStarted(
    BranchName Name,
    BranchId Id,
    BranchOrigin Origin,
    EventSequenceNumber ForkPoint,
    IEnumerable<string> Tags,
    TimeSpan LeaseDuration,
    TimeSpan GracePeriod,
    DateTimeOffset LeaseExpires);
