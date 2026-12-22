// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks;

/// <summary>
/// The exception that is thrown when a read model cannot be written exactly once because the UUID of its collection cannot be read.
/// </summary>
/// <param name="container">The container being written.</param>
/// <param name="database">The database holding it.</param>
/// <param name="reason">Why the UUID cannot be read.</param>
/// <param name="innerException">The error the server returned, if any.</param>
public class CollectionIdentityUnavailable(ReadModelContainerName container, string database, string reason, Exception? innerException = null)
    : Exception($"Cannot write read model container '{container}' in database '{database}' exactly once: {reason}", innerException)
{
    /// <summary>
    /// The credential may not list collections.
    /// </summary>
    /// <param name="container">The container being written.</param>
    /// <param name="database">The database holding it.</param>
    /// <param name="innerException">The error the server returned.</param>
    /// <returns>The <see cref="CollectionIdentityUnavailable"/>.</returns>
    public static CollectionIdentityUnavailable NotAllowed(ReadModelContainerName container, string database, Exception innerException) =>
        new(container, database, "the credential is not allowed to run listCollections. Grant the listCollections action on the database.", innerException);

    /// <summary>
    /// The server returned no UUID.
    /// </summary>
    /// <param name="container">The container being written.</param>
    /// <param name="database">The database holding it.</param>
    /// <returns>The <see cref="CollectionIdentityUnavailable"/>.</returns>
    public static CollectionIdentityUnavailable NotReturned(ReadModelContainerName container, string database) =>
        new(container, database, "the server did not return a UUID for the collection.");
}
