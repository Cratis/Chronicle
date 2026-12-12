// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Branches;

/// <summary>
/// The exception that is thrown when an event store implementation does not support rehearsals and branches.
/// </summary>
/// <param name="eventStoreType">The type of the event store implementation.</param>
public class BranchesNotSupported(Type eventStoreType)
    : Exception($"The event store implementation '{eventStoreType.FullName}' does not support rehearsals and branches.");
