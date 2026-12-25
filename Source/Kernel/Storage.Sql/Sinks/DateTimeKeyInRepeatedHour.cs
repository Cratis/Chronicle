// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.Storage.Sql.Sinks;

/// <summary>
/// The exception thrown when a date and time key falls in the hour that the PostgreSQL session time zone repeats when
/// daylight saving ends.
/// </summary>
/// <param name="readModel">The read model the key belongs to.</param>
/// <param name="timeZone">The session time zone of the connection.</param>
public class DateTimeKeyInRepeatedHour(ReadModelIdentifier readModel, string timeZone) : Exception(
    $"Read model '{readModel}' cannot use this date and time key on PostgreSQL with session time zone '{timeZone}': " +
    "the key falls in the hour that is repeated when daylight saving ends, and two instants in it are stored as the same value.");
