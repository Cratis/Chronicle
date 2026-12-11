// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Branches;

/// <summary>
/// Represents a reference to a branch: its name and the identifier the application supplied.
/// </summary>
/// <param name="Name">The <see cref="BranchName"/>.</param>
/// <param name="Id">The <see cref="BranchId"/>.</param>
[GenerateSerializer]
[Alias("Cratis.Chronicle.Concepts.Branches.BranchReference")]
public record BranchReference([Id(0)] BranchName Name, [Id(1)] BranchId Id);
