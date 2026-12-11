// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.EventStores.ReadModels.for_ReadModelDefinitionsStorage.given;
using Cratis.Chronicle.Storage.Sql.for_Database.given;
using Cratis.Chronicle.Storage.Sql.Sinks;
using KernelDefinition = Cratis.Chronicle.Concepts.ReadModels.ReadModelDefinition;

namespace Cratis.Chronicle.Storage.Sql.EventStores.ReadModels.for_ReadModelDefinitionsStorage;

[Trait("Category", "Container")]
[Collection(SqlServerCollection.Name)]
public class when_finding_a_saved_read_model_with_different_letter_case_on_sql_server(SqlServerFixture fixture) : a_sql_server_database(fixture)
{
    ReadModelDefinitionsStorage _storage;
    KernelDefinition? _result;

    async Task Establish()
    {
        _storage = new(Store, Database);
        await _storage.Save(OrdersReadModel.Definition());
    }

    async Task Because() => _result = await _storage.FindOrDefault("Orders");

    [Fact]
    void should_return_the_definition_with_its_original_identifier()
    {
        // The projection rejects this result because its identifier does not match the requested casing.
        (_result?.Identifier.Value).ShouldEqual("orders");
    }
}
