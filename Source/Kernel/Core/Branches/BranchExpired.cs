// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Branches;

/// <summary>
/// The event that occurs when the lease of a branch ran out; the branch is read-only from then on.
/// </summary>
/// <param name="Name">The <see cref="BranchName"/>.</param>
/// <param name="Id">The <see cref="BranchId"/>.</param>
/// <param name="GraceEnds">When the grace period ends and the branch is purged unless it is renewed or merged before.</param>
[EventType, AllEventStores]
public record BranchExpired(BranchName Name, BranchId Id, DateTimeOffset GraceEnds);
