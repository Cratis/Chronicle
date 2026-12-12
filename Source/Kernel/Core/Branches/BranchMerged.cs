// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Branches;

/// <summary>
/// The event that occurs when a rehearsal or branch has been merged into its origin, which ends it.
/// </summary>
/// <param name="Name">The <see cref="BranchName"/>.</param>
/// <param name="Id">The <see cref="BranchId"/>.</param>
/// <param name="Kind">The <see cref="BranchKind"/>: a rehearsal or a branch.</param>
/// <param name="MergedEvents">How many events were merged.</param>
[EventType, AllEventStores]
public record BranchMerged(BranchName Name, BranchId Id, BranchKind Kind, int MergedEvents);
