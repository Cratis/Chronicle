// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.Storage.Sql.Sinks;

/// <summary>
/// The exception thrown when a legacy date and time key cannot be used because the PostgreSQL session time zone is unknown.
/// </summary>
/// <param name="readModel">The read model the key belongs to.</param>
/// <param name="timeZone">The time zone of the connection.</param>
public class DateTimeKeyInUnknownTimeZone(ReadModelIdentifier readModel, string timeZone) : Exception(
    $"Read model '{readModel}' cannot use a legacy date and time key in the unknown PostgreSQL session time zone '{timeZone}'. Replay the read model.");
