// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.Sinks;
using KernelBehaviorPattern = Cratis.Chronicle.Concepts.Patterns.BehaviorPattern;

namespace Cratis.Chronicle.Storage.MongoDB.Patterns.for_BehaviorPatternStorage.when_getting_matching;

[Collection(MongoDBCollection.Name)]
public class for_one_scope(MongoDBFixture fixture) : given.a_storage_with_patterns_for_two_scopes(fixture)
{
    IEnumerable<KernelBehaviorPattern> _matches = default!;

    async Task Because() => _matches = await _storage.GetMatching("user-42", [_mondayMorning.Facets.Key]);

    [Fact] void should_return_only_the_matching_pattern_in_the_requested_scope() => _matches.ShouldContainOnly(_mondayMorning);
}
