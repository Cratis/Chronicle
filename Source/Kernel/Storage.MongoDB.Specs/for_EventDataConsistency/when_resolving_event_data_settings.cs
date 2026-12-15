// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.for_EventDataConsistency;

public class when_resolving_event_data_settings
{
    [Theory]
    [InlineData("", "majority", null, null)]
    [InlineData("?readPreference=secondary&readConcernLevel=local&w=1", "majority", null, null)]
    [InlineData("?readPreference=nearest&readConcernLevel=available&w=0", "majority", null, null)]
    [InlineData("?safe=false", "majority", null, null)]
    [InlineData("?w=1&journal=true&wtimeoutMS=250", "majority", true, 250)]
    [InlineData("?w=majority&journal=false&wtimeoutMS=500", "majority", false, 500)]
    [InlineData("?w=2&journal=false&wtimeoutMS=750", "2", false, 750)]
    [InlineData("?w=twoRegions&journal=true&wtimeoutMS=1000", "twoRegions", true, 1000)]
    [InlineData("?readConcernLevel=linearizable", "majority", null, null, ReadConcernLevel.Linearizable)]
    [InlineData("?readConcernLevel=snapshot", "majority", null, null, ReadConcernLevel.Snapshot)]
    public void should_apply_the_policy_without_changing_journal_or_timeout(
        string options,
        string w,
        bool? journal,
        int? timeoutMilliseconds,
        ReadConcernLevel collectionReadConcern = ReadConcernLevel.Majority)
    {
        var configured = MongoClientSettings.FromConnectionString($"mongodb://localhost:27017/{options}");
        var writeConcern = new WriteConcern(
            WriteConcern.WValue.Parse(w),
            timeoutMilliseconds is { } timeout ? TimeSpan.FromMilliseconds(timeout) : null,
            journal: journal);

        var collection = EventDataConsistency.ResolveCollection(configured);
        var transaction = EventDataConsistency.ResolveTransaction(configured);

        collection.ReadPreference.ShouldEqual(ReadPreference.Primary);
        collection.ReadConcern.Level.ShouldEqual(collectionReadConcern);
        collection.WriteConcern.ShouldEqual(writeConcern);
        transaction.ReadPreference.ShouldEqual(ReadPreference.Primary);
        transaction.ReadConcern.ShouldEqual(ReadConcern.Majority);
        transaction.WriteConcern.ShouldEqual(writeConcern);
    }
}
