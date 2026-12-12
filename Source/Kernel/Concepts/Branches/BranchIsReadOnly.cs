// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Branches;

/// <summary>
/// The exception that is thrown when events are appended to a branch that has expired or ended.
/// </summary>
/// <param name="name">The <see cref="BranchName"/>.</param>
/// <param name="id">The <see cref="BranchId"/>.</param>
/// <param name="status">The <see cref="BranchStatus"/> it has.</param>
public class BranchIsReadOnly(BranchName name, BranchId id, BranchStatus status) : Exception($"Branch '{name}' with id '{id}' is {status} and read-only. Renew its lease to write to it again.");
