// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.EntityFrameworkCore;
using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.Storage.Sql.for_DatabaseName.when_selecting_a_suffixed_name;

public class and_it_fits : Specification
{
    string _result;

    void Because() => _result = DatabaseName.WithSuffix("Orders", BranchSuffix.For(new RehearsalName("Staging")), DatabaseType.PostgreSql);

    [Fact] void should_join_the_name_and_the_suffix() => _result.ShouldEqual("Orders~staging");
}
