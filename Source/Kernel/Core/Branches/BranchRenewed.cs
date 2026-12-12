// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Branches;

/// <summary>
/// The event that occurs when the lease of a branch has been renewed.
/// </summary>
/// <param name="Name">The <see cref="BranchName"/>.</param>
/// <param name="Id">The <see cref="BranchId"/>.</param>
/// <param name="LeaseExpires">When the renewed lease runs out.</param>
[EventType, AllEventStores]
public record BranchRenewed(BranchName Name, BranchId Id, DateTimeOffset LeaseExpires);
