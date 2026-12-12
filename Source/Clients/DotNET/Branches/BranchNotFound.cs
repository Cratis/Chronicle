// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Branches;

/// <summary>
/// The exception that is thrown when a branch the kernel just changed cannot be read back.
/// </summary>
/// <param name="name">The <see cref="BranchName"/>.</param>
/// <param name="id">The <see cref="BranchId"/>.</param>
public class BranchNotFound(BranchName name, BranchId id) : Exception($"There is no branch named '{name}' with id '{id}'.");
