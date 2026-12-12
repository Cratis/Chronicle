// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.for_BranchCollectionNames;

public class when_listing_the_collections_of_a_rehearsal_or_branch : Specification
{
    static readonly BranchSuffix _rehearsal = BranchScope.ForRehearsal("tenant-a", "Staging").Suffix;
    static readonly BranchSuffix _branchOfRehearsal = BranchScope.ForBranch("tenant-a", "Staging", "run-1").Suffix;
    static readonly BranchSuffix _branchOfMain = BranchScope.ForBranch("tenant-a", BranchOrigin.Main, "run-1").Suffix;
    static readonly string[] _names =
    [
        "event-log",
        "event-log~staging",
        "observers~staging",
        $"event-log~{_branchOfRehearsal.Value}",
        $"event-log~{_branchOfMain.Value}",
        "event-log+orders+constraint~staging"
    ];

    [Fact] void should_list_the_rehearsal_s_own_collections_by_main_s_names() => BranchCollectionNames.Owned(_names, _rehearsal).ShouldContainOnly("event-log", "observers", "event-log+orders+constraint");
    [Fact] void should_list_the_branch_of_the_rehearsal_s_own() => BranchCollectionNames.Owned(_names, _branchOfRehearsal).ShouldContainOnly("event-log");
    [Fact] void should_not_give_a_branch_of_main_the_collections_of_a_branch_of_a_rehearsal() => BranchCollectionNames.Owned([$"event-log~{_branchOfRehearsal.Value}"], _branchOfMain).ShouldBeEmpty();
    [Fact] void should_filter_on_an_exact_name() => BranchCollectionNames.Matching(["event-log", "observers"], new BsonDocument("name", "observers")).ShouldContainOnly("observers");
    [Fact] void should_filter_on_a_regular_expression() => BranchCollectionNames.Matching(["event-log+a+constraint", "observers"], new BsonDocument("name", new BsonRegularExpression(@"^.+\+.+\+constraint$"))).ShouldContainOnly("event-log+a+constraint");
    [Fact] void should_refuse_a_filter_on_something_other_than_the_name() => Catch.Exception(() => _ = BranchCollectionNames.Matching(["event-log"], new BsonDocument("type", "collection")).ToArray()).ShouldBeOfExactType<NotSupportedException>();

    [Fact]
    void should_filter_on_a_set_of_names() =>
        BranchCollectionNames.Matching(["a", "b", "c"], Builders<BsonDocument>.Filter.In("name", ["a", "c"])).ShouldContainOnly("a", "c");
}
