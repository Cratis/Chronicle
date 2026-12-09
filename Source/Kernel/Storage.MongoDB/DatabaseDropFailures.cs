// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB;

/// <summary>
/// Classifies a failed database drop by whether the server can have applied it.
/// </summary>
internal static class DatabaseDropFailures
{
    // Codes the server answers with when it refuses a command before running any of it.
    const int Unauthorized = 13;
    const int NotWritablePrimary = 10107;
    const int NotPrimaryNoSecondaryOk = 13435;

    /// <summary>
    /// Determines whether a drop failed before it could have changed anything on the server.
    /// </summary>
    /// <remarks>
    /// Only failures that are known to happen before the command is sent, or that the server answers with a refusal
    /// to run it at all, qualify. Anything else — a lost connection, a timeout, a write concern error, an interrupted
    /// drop or an unknown failure — may have dropped all or part of the database.
    /// </remarks>
    /// <param name="error">The failure of the drop.</param>
    /// <returns>True when the drop certainly did not run.</returns>
    public static bool WasNotApplied(Exception error) => error switch
    {
        MongoConnectionPoolPausedException or MongoWaitQueueFullException or MongoAuthenticationException => true,
        MongoWriteConcernException => false,
        MongoCommandException command => command.Code is Unauthorized or NotWritablePrimary or NotPrimaryNoSecondaryOk,
        _ => false
    };
}
