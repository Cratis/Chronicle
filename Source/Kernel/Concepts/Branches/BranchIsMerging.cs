// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Branches;

/// <summary>
/// The exception that is thrown when a rehearsal or branch is read-only while it is being merged.
/// </summary>
/// <param name="scope">The <see cref="BranchScope"/> being merged.</param>
public class BranchIsMerging(BranchScope scope)
    : BranchIsReadOnly($"'{scope}' is read-only while it is being merged.");
