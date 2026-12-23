// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Storage.Sql;

/// <summary>
/// Represents what a live query needs to be woken by a change in the database.
/// </summary>
/// <param name="Options">The push options of the database.</param>
/// <param name="Resolve">Resolves the table the live query reads.</param>
/// <param name="LoggerFactory">The logger factory for the change listener.</param>
internal sealed record LiveQueryPush(LiveQueryPushOptions Options, ResolveWatchedTable Resolve, ILoggerFactory LoggerFactory);
