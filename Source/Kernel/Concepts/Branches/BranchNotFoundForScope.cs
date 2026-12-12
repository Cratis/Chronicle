// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Branches;

/// <summary>
/// The exception that is thrown when appending to a branch that the branch catalog does not hold as open.
/// </summary>
/// <param name="scope">The <see cref="BranchScope"/> that was addressed.</param>
public class BranchNotFoundForScope(BranchScope scope)
    : Exception($"There is no open branch for '{scope}'. Start the branch before appending to it.");
