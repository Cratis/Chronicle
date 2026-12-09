// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.MongoDB;

/// <summary>
/// The exception that is thrown when the client of a database handle is used to reach another database. Operations are
/// admitted against the handle's own database, so a removal of the other database would not wait for them.
/// </summary>
/// <param name="handleDatabase">The database the handle was opened for.</param>
/// <param name="requestedDatabase">The other database that was asked for.</param>
public class CrossDatabaseAccessRefused(string handleDatabase, string? requestedDatabase)
    : InvalidOperationException($"The client of the MongoDB database handle for '{handleDatabase}' only serves that database, not '{requestedDatabase}'; open a handle for it through the storage connections.");
