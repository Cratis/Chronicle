// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Configuration;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_NamedSinkDatabases;

[Collection(MongoDBCollection.Name)]
public class when_getting_a_read_model_database(MongoDBFixture fixture) : Specification
{
    [Theory]
    [InlineData(null, "Cratis.Chronicle.NamedSink")]
    [InlineData("my-sink", "my-sink")]
    void should_name_the_client(string? configuredName, string expectedName)
    {
        var url = new MongoUrlBuilder(fixture.ConnectionString) { ApplicationName = configuredName };
        var options = new ChronicleOptions();
        options.Sinks.Configurations["audit"] = new SinkConfiguration
        {
            Type = WellKnownSinkTypes.MongoDB,
            ConnectionDetails = url.ToString()
        };
        var sinkDatabases = new NamedSinkDatabases(options);

        var database = sinkDatabases.GetReadModelDatabase("audit", MongoDBSpecDatabaseNames.New(), EventStoreNamespaceName.Default);

        using var client = database.Client;
        client.Settings.ApplicationName.ShouldEqual(expectedName);
    }
}
