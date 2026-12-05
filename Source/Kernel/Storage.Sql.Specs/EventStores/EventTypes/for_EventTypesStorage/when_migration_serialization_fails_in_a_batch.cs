// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Storage.Sql.EventStores.EventTypes.for_EventTypesStorage;

public class when_migration_serialization_fails_in_a_batch : when_migration_serialization_fails
{
    protected override Task Register(EventTypeDefinition definition) => RegisterBatch(definition);
}
