// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using MongoDB.Bson;
using MongoDB.Driver;
using MongoDB.Driver.Core.Events;

namespace Cratis.Chronicle.Storage.MongoDB.for_EventStoreNamespaceStorage.given;

/// <summary>An isolated three-member replica set. Elections in one spec must not affect other specs or an external server.</summary>
public sealed class BranchMergeReplicaSet : IAsyncLifetime
{
    const string StartReplicaSet = """
        set -e
        for port in 27017 27018 27019; do
            mkdir -p "/tmp/mongo-$port"
            mongod --replSet rs0 --bind_ip_all --port "$port" --dbpath "/tmp/mongo-$port" --fork --logpath "/tmp/mongo-$port/log"
        done
        mongosh --quiet --eval 'const result = rs.initiate({_id:"rs0",members:[{_id:0,host:"localhost:27017"},{_id:1,host:"localhost:27018"},{_id:2,host:"localhost:27019"}]}); if (result.ok !== 1) quit(1);'
        echo replica-configured
        exec tail -f /dev/null
        """;

    readonly IContainer _container = new ContainerBuilder(Environment.GetEnvironmentVariable("CHRONICLE_SPECS_MONGODB_IMAGE") ?? "mongo:8.2")
        .WithMongoDBKernelCompatibility()
        .WithCommand("/bin/sh", "-c", StartReplicaSet)
        .WithPortBinding(27017, assignRandomHostPort: true)
        .WithPortBinding(27018, assignRandomHostPort: true)
        .WithPortBinding(27019, assignRandomHostPort: true)
        .WithCreateParameterModifier(parameters =>
        {
            foreach (var binding in parameters.HostConfig.PortBindings.Values.SelectMany(bindings => bindings))
            {
                binding.HostIP = "127.0.0.1";
            }
        })
        .WithWaitStrategy(Wait.ForUnixContainer().UntilMessageIsLogged("replica-configured"))
        .Build();

    /// <inheritdoc/>
    public async ValueTask InitializeAsync() => await _container.StartMongoDBWithDiagnostics(TimeSpan.FromSeconds(60));

    /// <inheritdoc/>
    public ValueTask DisposeAsync() => _container.DisposeAsync();

    internal async Task<MongoClient> Primary(MongoServerAddress? excluding = null, Action<CommandStartedEvent>? observe = null)
    {
        var candidates = new[] { 27017, 27018, 27019 }.Select(port => new MongoClient(new MongoClientSettings
        {
            DirectConnection = true,
            Server = new MongoServerAddress(_container.Hostname, _container.GetMappedPublicPort(port)),
            ServerSelectionTimeout = TimeSpan.FromSeconds(4),
            WriteConcern = WriteConcern.W1,
            ClusterConfigurator = builder =>
            {
                if (observe is not null) builder.Subscribe(observe);
            }
        })).ToArray();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(40));
        while (!deadline.IsCancellationRequested)
        {
            foreach (var client in candidates)
            {
                if (client.Settings.Server.Equals(excluding)) continue;
                var hello = await client.GetDatabase("admin").RunCommandAsync<BsonDocument>(new BsonDocument("hello", 1), cancellationToken: deadline.Token);
                if (hello.GetValue("isWritablePrimary", false).AsBoolean) return client;
            }
            await Task.Delay(100, deadline.Token);
        }
        throw new TimeoutException("No eligible member of the test replica set became primary.");
    }
}
