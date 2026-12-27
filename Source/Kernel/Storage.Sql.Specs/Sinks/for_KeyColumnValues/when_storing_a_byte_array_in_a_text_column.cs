// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.EntityFrameworkCore;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.ReadModels;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_KeyColumnValues;

public class when_storing_a_byte_array_in_a_text_column : Specification
{
    readonly byte[] _key = [1, 2, 3];
    object? _result;

    void Because() => _result = KeyColumnValues.For(new ProjectedColumn("id", typeof(string), true, false, false, false), _key, DatabaseType.Sqlite);

    [Fact] void should_not_turn_it_into_its_type_name() => _result.ShouldEqual(_key);
}
