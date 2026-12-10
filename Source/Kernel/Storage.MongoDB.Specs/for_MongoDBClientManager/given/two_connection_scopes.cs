// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using Cratis.Arc.Connections;
using Cratis.Chronicle.Configuration;
using MongoDB.Driver;
using MongoDB.Driver.Core.Clusters;
using MongoDB.Driver.Core.Configuration;
using MongoDB.Driver.Core.Connections;
using MongoDB.Driver.Core.Events;
using MongoDB.Driver.Core.Servers;

namespace Cratis.Chronicle.Storage.MongoDB.for_MongoDBClientManager.given;

public class two_connection_scopes : a_client_manager
{
    protected ICachingConnectionResolver _resolver;
    protected ConnectionRequest _firstRequest;
    protected ConnectionRequest _secondRequest;
    protected MongoClientSettings _firstSettings;
    protected MongoClientSettings _secondSettings;

    void Establish()
    {
        _resolver = Substitute.For<ICachingConnectionResolver>();
        _firstRequest = StorageConnectionRequests.For(WellKnownConnectionStorage.MongoDB, ConnectionPurpose.Runtime, StorageConnectionKind.Namespace, "orders", "first");
        _secondRequest = StorageConnectionRequests.For(WellKnownConnectionStorage.MongoDB, ConnectionPurpose.Runtime, StorageConnectionKind.Namespace, "orders", "second");
        _firstSettings = SettingsFor(_firstRequest);
        _secondSettings = SettingsFor(_secondRequest);
    }

    protected static ConnectionOpeningFailedEvent AuthenticationFailure()
    {
        var connectionId = new ConnectionId(new ServerId(new ClusterId(), new DnsEndPoint("shared", 27017)));
        var failure = new MongoConnectionException(connectionId, "Opening failed", new MongoAuthenticationException(connectionId, "Authentication failed"));
        return new(connectionId, new ConnectionSettings(), failure, null);
    }

    MongoClientSettings SettingsFor(ConnectionRequest request)
    {
        var listener = new MongoDBAuthenticationFailureListener(_resolver, request);
        var settings = CreateSettings();
        settings.ClusterConfigurator = listener.ConfigureCluster;
        return settings;
    }
}
