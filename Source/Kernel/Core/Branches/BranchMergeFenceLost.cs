// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.Branches;

/// <summary>
/// The exception that is thrown when the merge no longer holds its write fence.
/// </summary>
/// <param name="scope">The <see cref="BranchScope"/> being merged.</param>
public class BranchMergeFenceLost(BranchScope scope)
    : Exception($"Merging '{scope}' could not be recorded because its write fence was lost.");
