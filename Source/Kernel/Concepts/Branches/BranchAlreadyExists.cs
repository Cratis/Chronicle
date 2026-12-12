// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Branches;

/// <summary>
/// The exception that is thrown when a branch is started with the name and identifier of one that exists.
/// </summary>
/// <param name="name">The <see cref="BranchName"/>.</param>
/// <param name="id">The <see cref="BranchId"/>.</param>
public class BranchAlreadyExists(BranchName name, BranchId id) : Exception($"A branch named '{name}' with id '{id}' already exists. Get it instead of starting it again, or use another identifier.");
