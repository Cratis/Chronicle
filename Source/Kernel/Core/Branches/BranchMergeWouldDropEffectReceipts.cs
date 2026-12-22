// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.Branches;

/// <summary>
/// The exception that is thrown when a merge would copy events without their effect receipts.
/// </summary>
/// <param name="scope">The rehearsal or branch that could not be merged.</param>
/// <param name="cause">The error that prevented checking receipt coverage, if any.</param>
public class BranchMergeWouldDropEffectReceipts(BranchScope scope, Exception? cause = null)
    : Exception(
        cause is null
            ? $"{nameof(BranchMergeWouldDropEffectReceipts)}: Merging '{scope}' would copy events without their effect receipts. Nothing was merged. Leave those events out of the selection, which deletes them when the merge succeeds, or discard the branch."
            : $"{nameof(BranchMergeWouldDropEffectReceipts)}: Cannot verify that merging '{scope}' would not drop effect receipts. Nothing was merged.",
        cause);
