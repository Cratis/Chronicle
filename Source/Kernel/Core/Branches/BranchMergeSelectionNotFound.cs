// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Branches;

/// <summary>
/// The exception that is thrown when a selective merge names events the rehearsal or branch does not have.
/// </summary>
/// <param name="scope">The <see cref="BranchScope"/> that was merged.</param>
/// <param name="missing">The selected sequence numbers that do not exist.</param>
public class BranchMergeSelectionNotFound(BranchScope scope, IEnumerable<EventSequenceNumber> missing)
    : Exception($"Merging '{scope}' was rejected: its event log has no events at {string.Join(", ", missing.Select(_ => _.Value))}. Nothing was merged.");
