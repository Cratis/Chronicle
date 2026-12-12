// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.Branches;

/// <summary>
/// The exception that is thrown when a branch lifecycle event could not be appended to the system event sequence.
/// </summary>
/// <param name="name">The <see cref="BranchName"/>.</param>
/// <param name="id">The <see cref="BranchId"/>.</param>
/// <param name="eventType">The type of the event that could not be appended.</param>
public class BranchLifecycleEventCouldNotBeAppended(BranchName name, BranchId id, Type eventType)
    : Exception($"The '{eventType.Name}' event for branch '{name}' with id '{id}' could not be appended, so the change was not saved.");
