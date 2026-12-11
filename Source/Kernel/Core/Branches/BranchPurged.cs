// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Branches;

/// <summary>
/// The event that occurs when the grace period of an expired branch ran out and the branch was purged.
/// </summary>
/// <param name="Name">The <see cref="BranchName"/>.</param>
/// <param name="Id">The <see cref="BranchId"/>.</param>
[EventType, AllEventStores]
public record BranchPurged(BranchName Name, BranchId Id);
