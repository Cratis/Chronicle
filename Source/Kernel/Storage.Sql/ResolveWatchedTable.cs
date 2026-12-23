// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql;

/// <summary>
/// Resolves the table a live query reads, at the moment the live query starts.
/// </summary>
/// <returns>The table, or null when the live query can only poll.</returns>
internal delegate Task<WatchedTable?> ResolveWatchedTable();
