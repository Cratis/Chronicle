// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.EventSequences;

namespace Cratis.Chronicle.Branches;

/// <summary>The exception thrown when a merge loses its origin fence before appending a batch.</summary>
/// <param name="scope">The branch scope being merged.</param>
/// <param name="sequence">The origin sequence.</param>
public class BranchMergeOriginFenceLost(BranchScope scope, EventSequenceId sequence)
    : Exception($"Merging '{scope}' into '{sequence}' stopped because its origin fence was lost. Merge again; events already merged are not appended twice.");
