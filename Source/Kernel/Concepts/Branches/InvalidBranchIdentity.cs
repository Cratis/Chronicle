// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Branches;

/// <summary>
/// The exception that is thrown when a branch name or identifier is not usable.
/// </summary>
/// <param name="what">What was refused, the name or the identifier.</param>
/// <param name="value">The value that was refused.</param>
/// <param name="reason">Why it was refused.</param>
public class InvalidBranchIdentity(string what, string value, string reason) : Exception($"'{value}' is not a valid branch {what}: {reason}.");
