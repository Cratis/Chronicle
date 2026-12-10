// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.Metrics;
using Cratis.Arc.Connections;
using Cratis.Arc.MongoDB;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Storage.MongoDB.for_MongoDBClientManager.given;
using Cratis.Chronicle.Storage.MongoDB.for_MongoDBCommandTelemetry;
using Microsoft.Extensions.Options;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.for_MongoDBStorageConnections;

public class when_releasing_databases : Specification
{
    [Fact]
    void should_retire_every_oidc_scope_and_not_reuse_its_old_credential()
    {
        using var meter = new Meter(nameof(should_retire_every_oidc_scope_and_not_reuse_its_old_credential));
        using var measurements = new TelemetryMeasurements(meter);
        var opened = new List<(MongoCredential Credential, IMongoClient Client)>();
        var connections = CreateConnections(
            settings =>
            {
                var client = CreateClient();
                opened.Add((settings.Credential, client));
                return client;
            },
            request => request.Scope[StorageConnectionRequests.Namespace] == "scram"
                ? new(Identity: new("user", "example"))
                : new(Identity: new(AccessToken: "token")),
            new(meter, TimeProvider.System));
        var handles = Enumerable.Range(0, 20).Select(index => Open(connections, $"namespace-{index}")).ToArray();
        var scram = Open(connections, "scram");
        var withOpenHandles = Retained(measurements);

        foreach (var handle in handles)
        {
            connections.Release(handle);
        }

        var afterRelease = Retained(measurements);
        var reopened = Open(connections, "namespace-0");

        withOpenHandles["oidc"].ShouldEqual(20d);
        afterRelease.Count.ShouldEqual(5);
        afterRelease["oidc"].ShouldEqual(0d);
        afterRelease["scram"].ShouldEqual(1d);
        afterRelease["none"].ShouldEqual(0d);
        afterRelease["x509"].ShouldEqual(0d);
        afterRelease["other"].ShouldEqual(0d);
        opened.Count.ShouldEqual(22);
        foreach (var (_, client) in opened.Take(20))
        {
            client.Received(1).Dispose();
        }

        opened[^1].Credential.Equals(opened[0].Credential).ShouldBeFalse();
        opened[^1].Client.DidNotReceive().Dispose();
        connections.Release(scram);
        connections.Release(reopened);
    }

    [Fact]
    void should_keep_the_shared_scram_client_until_both_scopes_are_released()
    {
        var client = CreateClient();
        var factoryCalls = 0;
        var connections = CreateConnections(
            _ =>
            {
                factoryCalls++;
                return client;
            },
            _ => new(Identity: new("user", "example")));
        var first = Open(connections, "first");
        var second = Open(connections, "second");

        connections.Release(first);
        connections.Release(first);
        client.DidNotReceive().Dispose();
        connections.Release(second);

        factoryCalls.ShouldEqual(1);
        client.Received(1).Dispose();
    }

    [Fact]
    void should_only_invalidate_scopes_still_using_a_shared_client()
    {
        var client = CreateClient();
        var factory = Substitute.For<IMongoDBOwnedClientFactory>();
        factory.CreateOwned(Arg.Any<MongoClientSettings>()).Returns(client);
        var manager = new MongoDBClientManager(Substitute.For<IMongoDBClientFactory>(), factory);
        var resolver = Substitute.For<ICachingConnectionResolver>();
        resolver.Resolve(Arg.Any<ConnectionRequest>(), Arg.Any<CancellationToken>()).Returns(new ResolvedConnection(Identity: new("user", "example")));
        var connections = CreateConnections(manager, resolver);
        var first = Open(connections, "first");
        var second = Open(connections, "second");
        connections.Release(first);

        manager.FailureHandlerFor(client)(two_connection_scopes.AuthenticationFailure());

        resolver.DidNotReceive().Invalidate(Arg.Is<ConnectionRequest>(request => request.Scope[StorageConnectionRequests.Namespace] == "first"));
        resolver.Received(1).Invalidate(Arg.Is<ConnectionRequest>(request => request.Scope[StorageConnectionRequests.Namespace] == "second"));
        connections.Release(second);
    }

    [Fact]
    void should_retire_the_client_and_clear_the_scope_when_opening_fails()
    {
        var failure = new InvalidOperationException();
        var failedClient = CreateClient();
        failedClient.GetDatabase(Arg.Any<string>(), Arg.Any<MongoDatabaseSettings>()).Returns(_ => throw failure);
        var replacement = CreateClient();
        var credentials = new List<MongoCredential>();
        var connections = CreateConnections(
            settings =>
            {
                credentials.Add(settings.Credential);
                return credentials.Count == 1 ? failedClient : replacement;
            },
            _ => new(Identity: new(AccessToken: "token")));

        var error = Catch.Exception(() => Open(connections, "namespace"));
        var opened = Open(connections, "namespace");

        ReferenceEquals(failure, error).ShouldBeTrue();
        failedClient.Received(1).Dispose();
        credentials[0].Equals(credentials[1]).ShouldBeFalse();
        ReferenceEquals(opened.GetNativeClient(), replacement).ShouldBeTrue();
        connections.Release(opened);
    }

    static IMongoDatabase Open(MongoDBStorageConnections connections, string @namespace) =>
        connections.GetDatabase(StorageConnectionKind.Namespace, $"store+es+{@namespace}", "store", @namespace);

    static Dictionary<string, double> Retained(TelemetryMeasurements measurements)
    {
        measurements.Clear();
        measurements.RefreshGauges();
        return measurements.For(MongoDBCommandTelemetry.RetainedClients)
            .ToDictionary(sample => (string)sample.Tags.Single().Value!, sample => sample.Value);
    }

    static IMongoClient CreateClient()
    {
        var client = Substitute.For<IMongoClient>();
        client.GetDatabase(Arg.Any<string>(), Arg.Any<MongoDatabaseSettings>()).Returns(_ =>
        {
            var database = Substitute.For<IMongoDatabase>();
            database.Client.Returns(client);
            return database;
        });
        return client;
    }

    static MongoDBStorageConnections CreateConnections(
        Func<MongoClientSettings, IMongoClient> create,
        Func<ConnectionRequest, ResolvedConnection> resolve,
        MongoDBCommandTelemetry? telemetry = null)
    {
        var factory = Substitute.For<IMongoDBOwnedClientFactory>();
        factory.CreateOwned(Arg.Any<MongoClientSettings>()).Returns(call => create(call.Arg<MongoClientSettings>()));
        var manager = new MongoDBClientManager(Substitute.For<IMongoDBClientFactory>(), factory, telemetry);
        var resolver = Substitute.For<ICachingConnectionResolver>();
        resolver.Resolve(Arg.Any<ConnectionRequest>(), Arg.Any<CancellationToken>()).Returns(call => resolve(call.Arg<ConnectionRequest>()));
        return CreateConnections(manager, resolver);
    }

    static MongoDBStorageConnections CreateConnections(MongoDBClientManager manager, ICachingConnectionResolver resolver)
    {
        var resolverFactory = Substitute.For<IConnectionResolverFactory>();
        resolverFactory.Create(Arg.Any<ConnectionResolutionOptions>()).Returns(resolver);
        var options = new ConnectionResolutionOptions();
        options.Connection.UseHttp(new Uri("https://platform.example/connections"));
        return new(
            Options.Create(new MongoDBOptions { Server = "mongodb://shared:27017" }),
            new StorageConnectionResolution(WellKnownConnectionStorage.MongoDB, options, resolverFactory),
            manager);
    }
}
