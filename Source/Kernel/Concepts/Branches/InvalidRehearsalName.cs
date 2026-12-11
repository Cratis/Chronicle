// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Branches;

/// <summary>
/// The exception that is thrown when a rehearsal name does not follow the rules for rehearsal names.
/// </summary>
/// <param name="name">The name that was refused.</param>
/// <param name="reason">Why it was refused.</param>
public class InvalidRehearsalName(string name, string reason) : Exception($"'{name}' is not a valid rehearsal name: {reason}.");
