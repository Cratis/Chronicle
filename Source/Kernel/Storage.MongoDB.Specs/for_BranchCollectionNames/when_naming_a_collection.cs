// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.Storage.MongoDB.for_BranchCollectionNames;

public class when_naming_a_collection : Specification
{
    [Fact] void should_leave_main_unchanged() => BranchCollectionNames.For("shop", "orders", BranchSuffix.None).ShouldEqual("orders");
    [Fact] void should_suffix_a_rehearsal_collection() => BranchCollectionNames.For("shop", "orders", BranchSuffix.For(new RehearsalName("Staging"))).ShouldEqual("orders~staging");
    [Fact] void should_suffix_a_branch_collection_with_ten_characters() => BranchCollectionNames.For("shop+es+Default", "event-log", BranchSuffix.For(new BranchId("a"))).ShouldEqual("event-log~zklycewkdo");
    [Fact] void should_refuse_a_collection_already_holding_the_separator() => Catch.Exception(() => BranchCollectionNames.For("shop", "orders~x", BranchSuffix.For(new RehearsalName("Staging")))).ShouldBeOfExactType<InvalidCollectionName>();
    [Fact] void should_refuse_a_namespace_beyond_the_mongodb_limit() => Catch.Exception(() => BranchCollectionNames.For("shop", new string('c', 250), BranchSuffix.For(new RehearsalName("Staging")))).ShouldBeOfExactType<InvalidCollectionName>();
}
