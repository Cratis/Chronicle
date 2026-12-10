// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.MongoDB;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage;
using Cratis.Choreography.Storage.MongoDB.Serialization;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Setup;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using MongoDB.Driver;
using Orleans.Providers.MongoDB.Utils;

namespace Cratis.Chronicle.Storage.MongoDB.for_MongoDBChronicleBuilderExtensions;

public class when_jobs_and_orleans_use_the_same_server : Specification
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    void should_keep_separate_application_names(bool jobsFirst)
    {
        var url = new MongoUrlBuilder { Server = new MongoServerAddress("localhost") }.ToMongoUrl();
        var factory = Substitute.For<IMongoDBClientFactory, IMongoDBOwnedClientFactory>();
        factory.Create(Arg.Any<MongoClientSettings>()).Returns(call => new MongoClient(call.Arg<MongoClientSettings>()));
        ((IMongoDBOwnedClientFactory)factory).CreateOwned(Arg.Any<MongoClientSettings>()).Returns(call => new MongoClient(call.Arg<MongoClientSettings>()));
        using var host = new HostBuilder()
            .UseOrleans((context, silo) =>
            {
                silo.UseLocalhostClustering();
                new ChronicleBuilder(silo, silo.Services, context.Configuration).WithMongoDB(url.ToString());
                silo.Services.AddSingleton(factory);
                silo.Services.AddSingleton(Substitute.For<IJobTypes>());
                silo.Services.AddSingleton(Substitute.For<ICustomSerializers>());
            })
            .Build();

        var orleansClient = host.Services.GetRequiredService<IMongoClientFactory>().Create("chronicle");
        var manager = host.Services.GetRequiredService<IMongoDBClientManager>();
        if (jobsFirst)
        {
            host.Services.GetRequiredService<IJobsStorage>();
        }

        using var storageClient = manager.GetClientFor(MongoClientSettings.FromUrl(url));
        if (!jobsFirst)
        {
            host.Services.GetRequiredService<IJobsStorage>();
        }

        orleansClient.Settings.ApplicationName.ShouldEqual("Cratis.Chronicle.Orleans");
        host.Services.GetRequiredService<IMongoClient>().Settings.ApplicationName.ShouldEqual("Cratis.Chronicle.Orleans");
        storageClient.Settings.ApplicationName.ShouldEqual("Cratis.Chronicle.Storage");
    }
}
