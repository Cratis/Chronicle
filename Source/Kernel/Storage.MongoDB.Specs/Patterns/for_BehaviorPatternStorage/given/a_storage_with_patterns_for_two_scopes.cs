// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Patterns;
using Cratis.Chronicle.Storage.MongoDB.Sinks;
using MongoDB.Driver;
using KernelBehaviorPattern = Cratis.Chronicle.Concepts.Patterns.BehaviorPattern;

namespace Cratis.Chronicle.Storage.MongoDB.Patterns.for_BehaviorPatternStorage.given;

public abstract class a_storage_with_patterns_for_two_scopes(MongoDBFixture fixture) : Specification
{
    protected BehaviorPatternStorage _storage = default!;
    protected KernelBehaviorPattern _mondayMorning = default!;
    protected KernelBehaviorPattern _forSomebodyElse = default!;
    IMongoDatabase _database = default!;

    async Task Establish()
    {
        _database = new MongoClient(fixture.ConnectionString).GetDatabase(MongoDBSpecDatabaseNames.New());
        var namespaceDatabase = Substitute.For<IEventStoreNamespaceDatabase>();
        namespaceDatabase.GetCollection<BehaviorPattern>(WellKnownCollectionNames.BehaviorPatterns)
            .Returns(_database.GetCollection<BehaviorPattern>(WellKnownCollectionNames.BehaviorPatterns));
        _storage = new(namespaceDatabase);

        var monday = Pattern("user-42", [new Facet(FacetName.Day, "Monday")]);
        _mondayMorning = Pattern("user-42", [new Facet(FacetName.Day, "Monday"), new Facet(FacetName.TimeBucket, "Morning")]);
        _forSomebodyElse = _mondayMorning with { GroupingKey = "user-7" };

        await _storage.Save([_mondayMorning, monday, _forSomebodyElse]);
    }

    Task Destroy() => _database.Client.DropDatabaseAsync(_database.DatabaseNamespace.DatabaseName);

    static KernelBehaviorPattern Pattern(PatternGroupingKey groupingKey, IEnumerable<Facet> facets) =>
        new(groupingKey, new FacetSet(facets), 10, 0.9d, 0.5d, 1d, DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch);
}
