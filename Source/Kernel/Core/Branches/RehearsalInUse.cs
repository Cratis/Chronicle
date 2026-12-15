// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.Branches;

/// <summary>
/// Thrown when a rehearsal cannot be discarded or used while discard is in progress.
/// </summary>
/// <param name="rehearsal">The rehearsal.</param>
/// <param name="reason">Why the rehearsal is in use.</param>
public class RehearsalInUse(RehearsalName rehearsal, string reason)
    : Exception($"Rehearsal '{rehearsal}' is in use: {reason}.");
