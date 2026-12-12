// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.Storage.MongoDB.for_DatabaseNames;

public class when_getting_the_rehearsal_event_sequence_database_name : Specification
{
    [Fact] void should_suffix_the_namespace_database_with_the_lowercased_rehearsal() => DatabaseNames.ForRehearsalEventStoreNamespace("shop", "tenant-a", "Staging").ShouldEqual("shop+es+tenant-a~staging");
    [Fact] void should_keep_the_prefix_in_front() => DatabaseNames.ForRehearsalEventStoreNamespace("shop", "Default", "Staging", "test-").ShouldEqual("test-shop+es+Default~staging");
    [Fact] void should_leave_main_unchanged() => DatabaseNames.ForEventStoreNamespace("shop", "tenant-a").ShouldEqual("shop+es+tenant-a");
    [Fact] void should_refuse_a_reserved_rehearsal_name() => Catch.Exception(() => DatabaseNames.ForRehearsalEventStoreNamespace("shop", "tenant-a", "Production")).ShouldBeOfExactType<InvalidRehearsalName>();
    [Fact] void should_refuse_a_namespace_holding_the_separator() => Catch.Exception(() => DatabaseNames.ForRehearsalEventStoreNamespace("shop", "a~b", "Staging")).ShouldBeOfExactType<InvalidDatabaseName>();
    [Fact] void should_refuse_a_name_beyond_the_mongodb_limit() => Catch.Exception(() => DatabaseNames.ForRehearsalEventStoreNamespace("shop", new string('n', 40), "Staging-with-a-long-name")).ShouldBeOfExactType<InvalidDatabaseName>();
}
