// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Branches;

/// <summary>
/// The exception that is thrown when a branch that has ended is renewed, discarded or otherwise changed.
/// </summary>
/// <param name="name">The <see cref="BranchName"/>.</param>
/// <param name="id">The <see cref="BranchId"/>.</param>
/// <param name="status">The <see cref="BranchStatus"/> it ended with.</param>
public class BranchIsNotOpen(BranchName name, BranchId id, BranchStatus status) : Exception($"Branch '{name}' with id '{id}' has ended ({status}) and can no longer be changed.");
