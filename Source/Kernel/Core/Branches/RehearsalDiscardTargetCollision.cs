// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Branches;

/// <summary>
/// Thrown when a rehearsal discard target overlaps storage belonging to production or another scope.
/// </summary>
/// <param name="target">The ambiguous target name.</param>
public class RehearsalDiscardTargetCollision(string target)
    : Exception($"Cannot discard the rehearsal: target '{target}' overlaps storage owned by production or another scope.");
