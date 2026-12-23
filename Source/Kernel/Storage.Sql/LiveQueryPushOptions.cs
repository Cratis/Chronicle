// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql;

/// <summary>
/// Represents how live queries are woken by a change in the database instead of only polling.
/// </summary>
/// <param name="SafetyPollInterval">The longest a live query waits for a change signal before it reads anyway.</param>
/// <param name="MinimumInterval">The shortest time between two reads of a live query, however often the table changes.</param>
public sealed record LiveQueryPushOptions(TimeSpan SafetyPollInterval, TimeSpan MinimumInterval);
