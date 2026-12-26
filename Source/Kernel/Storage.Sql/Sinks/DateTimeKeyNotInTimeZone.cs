// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.Storage.Sql.Sinks;

/// <summary>
/// The exception thrown when a stored date and time key does not exist in the PostgreSQL session time zone.
/// </summary>
/// <param name="readModel">The read model the key belongs to.</param>
/// <param name="timeZone">The session time zone of the connection.</param>
public class DateTimeKeyNotInTimeZone(ReadModelIdentifier readModel, string timeZone) : Exception(
    $"Read model '{readModel}' has a stored date and time key that does not exist in the PostgreSQL session time zone '{timeZone}'. " +
    "If the time zone was changed, replay the read model.");
