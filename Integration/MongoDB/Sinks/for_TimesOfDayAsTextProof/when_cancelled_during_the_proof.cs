// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.Sinks;
using MongoDB.Driver;
using MongoDB.Driver.Core.Events;
using context = Cratis.Chronicle.MongoDB.Integration.Sinks.for_TimesOfDayAsTextProof.when_cancelled_during_the_proof.context;

namespace Cratis.Chronicle.MongoDB.Integration.Sinks.for_TimesOfDayAsTextProof;

[Collection(MongoDBCollection.Name)]
public class when_cancelled_during_the_proof(context context) : MongoDBGiven<context>(context)
{
    public class context(ChronicleInProcessFixture fixture) : Integration.given.a_mongo_client(fixture)
    {
        public bool WasCancelled;
        public string[] Remaining;

        async Task Because()
        {
            using var cancellation = new CancellationTokenSource();
            var settings = MongoClientSettings.FromConnectionString($"mongodb://localhost:{MongoDBPort}/?directConnection=true");
            settings.ClusterConfigurator = builder => builder.Subscribe<CommandSucceededEvent>(command =>
            {
                if (command.CommandName == "renameCollection") cancellation.Cancel();
            });
            using var client = new MongoClient(settings);
            var database = client.GetDatabase($"chronicle_text_proof_{Guid.NewGuid():N}");
            try
            {
                var failure = await Catch.Exception(() => TimesOfDayAsTextProof.Prove(database, cancellation.Token));
                WasCancelled = failure is OperationCanceledException;
                using var cursor = await database.ListCollectionNamesAsync();
                Remaining = [.. await cursor.ToListAsync()];
            }
            finally
            {
                await client.DropDatabaseAsync(database.DatabaseNamespace.DatabaseName);
            }
        }
    }

    [Fact] void should_report_cancellation() => Context.WasCancelled.ShouldBeTrue();
    [Fact] void should_remove_the_renamed_collection_despite_cancellation() => Context.Remaining.ShouldBeEmpty();
}
