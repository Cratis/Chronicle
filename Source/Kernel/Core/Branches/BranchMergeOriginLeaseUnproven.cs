// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.EventSequences;

namespace Cratis.Chronicle.Branches;

/// <summary>The exception thrown when a merge cannot prove its origin fence held throughout validation.</summary>
/// <param name="scope">The branch scope being merged.</param>
/// <param name="sequence">The origin sequence.</param>
public class BranchMergeOriginLeaseUnproven(BranchScope scope, EventSequenceId sequence)
    : Exception($"Merging '{scope}' into '{sequence}' stopped because its origin fence could not be proven throughout validation. Merge again.");
