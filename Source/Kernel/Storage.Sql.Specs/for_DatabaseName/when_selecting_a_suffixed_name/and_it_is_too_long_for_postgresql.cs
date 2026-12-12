// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using Cratis.Arc.EntityFrameworkCore;
using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.Storage.Sql.for_DatabaseName.when_selecting_a_suffixed_name;

public class and_it_is_too_long_for_postgresql : Specification
{
    readonly BranchSuffix _suffix = BranchSuffix.For(new BranchId("simulation-1"));
    string _first;
    string _second;

    void Because()
    {
        _first = DatabaseName.WithSuffix($"{new string('x', 60)}-first", _suffix, DatabaseType.PostgreSql);
        _second = DatabaseName.WithSuffix($"{new string('x', 60)}-second", _suffix, DatabaseType.PostgreSql);
    }

    [Fact] void should_fit_the_limit() => Encoding.UTF8.GetByteCount(_first).ShouldEqual(63);
    [Fact] void should_keep_the_whole_suffix_at_the_end() => _first.EndsWith($"~{_suffix.Value}", StringComparison.Ordinal).ShouldBeTrue();
    [Fact] void should_keep_the_beginning_of_the_name() => _first.StartsWith("xxxxxxxxxx", StringComparison.Ordinal).ShouldBeTrue();
    [Fact] void should_tell_names_sharing_their_beginning_apart() => _first.ShouldNotEqual(_second);
}
