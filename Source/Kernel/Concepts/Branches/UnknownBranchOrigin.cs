// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Branches;

/// <summary>
/// The exception that is thrown when a branch is started from a rehearsal that is not registered.
/// </summary>
/// <param name="origin">The origin that was asked for.</param>
public class UnknownBranchOrigin(BranchOrigin origin) : Exception($"'{origin}' is neither main nor a registered rehearsal, so a branch cannot be started from it.");
