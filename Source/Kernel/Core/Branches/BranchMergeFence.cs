// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Chronicle.Concepts.EventSequences;

namespace Cratis.Chronicle.Branches;

/// <summary>
/// Represents the reservation that makes a rehearsal or branch read-only during a merge.
/// </summary>
/// <param name="Token">The token that identifies the reservation.</param>
/// <param name="ConfirmedSequences">The sequences admitted to write before the reservation was acquired.</param>
[GenerateSerializer]
[Alias("Cratis.Chronicle.Branches.BranchMergeFence")]
public record BranchMergeFence([Id(0)] Guid Token, [Id(1)] ImmutableArray<EventSequenceId> ConfirmedSequences);
