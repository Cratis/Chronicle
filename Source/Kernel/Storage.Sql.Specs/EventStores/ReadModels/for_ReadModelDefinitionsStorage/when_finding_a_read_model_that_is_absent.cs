// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.EventStores.ReadModels.for_ReadModelDefinitionsStorage.given;
using Cratis.Chronicle.Storage.Sql.for_Database.given;
using KernelDefinition = Cratis.Chronicle.Concepts.ReadModels.ReadModelDefinition;

namespace Cratis.Chronicle.Storage.Sql.EventStores.ReadModels.for_ReadModelDefinitionsStorage;

public class when_finding_a_read_model_that_is_absent : a_sqlite_database
{
    ReadModelDefinitionsStorage _storage;
    KernelDefinition? _result;

    async Task Establish()
    {
        _storage = new("read-models-store", _database);
        await _storage.Save(OrdersReadModel.Definition());
    }

    async Task Because() => _result = await _storage.FindOrDefault("missing");

    [Fact] void should_return_null() => _result.ShouldBeNull();
}
