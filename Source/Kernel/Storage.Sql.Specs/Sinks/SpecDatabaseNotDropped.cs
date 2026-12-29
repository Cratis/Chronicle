// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.Sinks;

/// <summary>
/// The exception that is thrown when a specification database could not be dropped within the allowed attempts.
/// </summary>
/// <param name="name">The name of the database.</param>
/// <param name="blockers">What the server reports as using the database.</param>
/// <param name="innerException">The failure of the last attempt.</param>
internal sealed class SpecDatabaseNotDropped(string name, string blockers, Exception innerException)
    : Exception($"Could not drop specification database '{name}'. Blocked by: {blockers}. Last failure: {innerException.Message}", innerException);
