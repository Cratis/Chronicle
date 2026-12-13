// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.Storage.MongoDB.for_DatabaseNames;

public class when_getting_the_event_sequence_database_name_of_a_rehearsal_past_the_limit : Specification
{
    static readonly EventStoreNamespaceName _namespace = new(new string('n', 40));
    Exception _rehearsal;
    string _main;

    void Because()
    {
        _main = DatabaseNames.ForEventStoreNamespace("shop", _namespace);
        _rehearsal = Catch.Exception(() => DatabaseNames.ForEventStoreNamespace("shop", BranchScope.ForRehearsal(_namespace, "Staging-For-Partners").ScopedNamespace));
    }

    [Fact] void should_name_the_namespace_s_database() => _main.ShouldEqual($"shop+es+{_namespace}");
    [Fact] void should_refuse_the_rehearsal_s_database() => _rehearsal.ShouldBeOfExactType<InvalidDatabaseName>();
}
