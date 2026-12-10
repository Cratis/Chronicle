// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Connections;
using MongoDB.Driver;
using MongoDB.Driver.Core.Configuration;
using MongoDB.Driver.Core.Events;

namespace Cratis.Chronicle.Storage.MongoDB;

/// <summary>
/// Invalidates a scope's cached connection resolution when a MongoDB connection fails to authenticate.
/// </summary>
/// <param name="resolver">The caching connection resolver.</param>
/// <param name="request">The scope's connection request.</param>
internal sealed class MongoDBAuthenticationFailureListener(ICachingConnectionResolver resolver, ConnectionRequest request)
{
    /// <summary>
    /// Subscribes the listener to connection opening failures. The client manager recognizes this delegate
    /// and registers the listener to be notified through its shared dispatch instead.
    /// </summary>
    /// <param name="builder">The cluster builder.</param>
    public void ConfigureCluster(ClusterBuilder builder) =>
        builder.Subscribe<ConnectionOpeningFailedEvent>(OnConnectionOpeningFailed);

    /// <summary>
    /// Handles a connection that failed to open.
    /// </summary>
    /// <param name="event">The connection opening failure.</param>
    public void OnConnectionOpeningFailed(ConnectionOpeningFailedEvent @event)
    {
        if (IsAuthenticationFailure(@event.Exception))
        {
            resolver.Invalidate(request);
        }
    }

    static bool IsAuthenticationFailure(Exception? exception) => exception switch
    {
        null => false,
        MongoAuthenticationException => true,
        _ => IsAuthenticationFailure(exception.InnerException)
    };
}
