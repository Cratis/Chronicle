// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Storage.Sql.EventStores.EventTypes.for_EventTypesStorage;

public class when_registering_a_migration_extension_through_a_batch : when_registering_a_migration_extension
{
    protected override async Task<bool> Register(EventTypeDefinition definition) => (await RegisterBatch(definition)).Contains(definition.Id);
}
