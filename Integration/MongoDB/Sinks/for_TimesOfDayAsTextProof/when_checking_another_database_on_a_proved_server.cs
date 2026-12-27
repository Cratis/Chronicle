// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.Sinks;
using MongoDB.Bson;
using MongoDB.Driver;
using context = Cratis.Chronicle.MongoDB.Integration.Sinks.for_TimesOfDayAsTextProof.when_checking_another_database_on_a_proved_server.context;

namespace Cratis.Chronicle.MongoDB.Integration.Sinks.for_TimesOfDayAsTextProof;

[Collection(MongoDBCollection.Name)]
public class when_checking_another_database_on_a_proved_server(context context) : MongoDBGiven<context>(context)
{
    public class context(ChronicleInProcessFixture fixture) : Integration.given.a_mongo_client(fixture)
    {
        public string OldName;
        public string YoungName;
        public string OrdinaryName;
        public string ReadModelName;
        public string[] FirstNames;
        public string[] SecondNames;

        IMongoDatabase _first;
        IMongoDatabase _second;

        async Task Establish()
        {
            _first = _client.GetDatabase($"chronicle_text_proof_{Guid.NewGuid():N}");
            _second = _client.GetDatabase($"chronicle_text_proof_{Guid.NewGuid():N}");
            OldName = $"{TimesOfDayAsTextProof.Prefix}{ObjectId.GenerateNewId(DateTime.UtcNow.AddMinutes(-11))}";
            YoungName = $"{TimesOfDayAsTextProof.Prefix}{ObjectId.GenerateNewId()}";
            OrdinaryName = $"{TimesOfDayAsTextProof.Prefix}{ObjectId.GenerateNewId(DateTime.UtcNow.AddMinutes(-11))}";
            ReadModelName = $"{TimesOfDayAsTextProof.Prefix}{ObjectId.GenerateNewId(DateTime.UtcNow.AddMinutes(-11))}";
            await _second.CreateCollectionAsync(OrdinaryName);
            await TextTimeContainer.Create(_second, ReadModelName);
            await TextTimeContainer.Create(_second, OldName, TimesOfDayAsTextProof.Validator);
            await TextTimeContainer.Create(_second, YoungName, TimesOfDayAsTextProof.Validator);
        }

        async Task Because()
        {
            var proof = new TimesOfDayAsTextProof();
            await proof.Ensure(_first);
            await proof.Ensure(_second);
            FirstNames = await NamesIn(_first);
            SecondNames = await NamesIn(_second);
        }

        async Task Destroy()
        {
            await _client.DropDatabaseAsync(_first.DatabaseNamespace.DatabaseName);
            await _client.DropDatabaseAsync(_second.DatabaseNamespace.DatabaseName);
        }

        static async Task<string[]> NamesIn(IMongoDatabase database)
        {
            using var cursor = await database.ListCollectionNamesAsync();
            return [.. await cursor.ToListAsync()];
        }
    }

    [Fact] void should_finish_the_server_check_and_remove_its_temporary_collection() => Context.FirstNames.ShouldBeEmpty();
    [Fact] void should_remove_the_old_leftover_even_on_a_proved_server() => Context.SecondNames.ShouldNotContain(Context.OldName);
    [Fact] void should_leave_a_regular_collection_with_a_matching_name() => Context.SecondNames.ShouldContain(Context.OrdinaryName);
    [Fact] void should_leave_a_read_model_with_times_as_text_and_a_matching_name() => Context.SecondNames.ShouldContain(Context.ReadModelName);
    [Fact] void should_leave_a_young_collection_for_its_owner() => Context.SecondNames.ShouldContain(Context.YoungName);
}
