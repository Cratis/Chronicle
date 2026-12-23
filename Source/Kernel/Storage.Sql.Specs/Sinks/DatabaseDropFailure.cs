// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.Sinks;

/// <summary>
/// Defines the ways an attempt to drop a specification database can fail.
/// </summary>
internal enum DatabaseDropFailure
{
    /// <summary>
    /// Trying again would fail the same way.
    /// </summary>
    Permanent = 0,

    /// <summary>
    /// The database was still in use, so a later attempt can succeed.
    /// </summary>
    InUse = 1,

    /// <summary>
    /// The client stopped waiting. The server may still have dropped the database.
    /// </summary>
    TimedOut = 2
}
