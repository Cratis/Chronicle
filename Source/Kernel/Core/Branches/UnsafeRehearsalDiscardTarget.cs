// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Branches;

/// <summary>
/// Thrown when a rehearsal discard cannot safely address a storage target by name.
/// </summary>
/// <param name="reason">Why the target is unsafe.</param>
public class UnsafeRehearsalDiscardTarget(string reason)
    : Exception($"Cannot discard the rehearsal safely: {reason}.");
