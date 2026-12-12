// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.EventSequences.Branches;

/// <summary>
/// The exception that is thrown when a rehearsal tries to change the part of its event log that is production's.
/// </summary>
/// <param name="operation">What was attempted.</param>
public class ProductionEventLogIsReadOnly(string operation)
    : Exception($"A rehearsal reads production's event log up to its first own event, and cannot change it: {operation} is refused.");
