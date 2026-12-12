// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.EntityFrameworkCore;
using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.Storage.Sql.for_DatabaseName.when_selecting_a_suffixed_name;

public class and_it_is_main : Specification
{
    readonly string _name = new('x', 70);
    string _result;

    void Because() => _result = DatabaseName.WithSuffix(_name, BranchSuffix.None, DatabaseType.PostgreSql);

    [Fact] void should_name_it_exactly_as_before() => _result.ShouldEqual(DatabaseName.Physical(_name, DatabaseType.PostgreSql));
}
