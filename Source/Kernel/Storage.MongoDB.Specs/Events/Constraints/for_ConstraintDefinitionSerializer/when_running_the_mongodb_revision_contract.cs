// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events.Constraints;
using Cratis.Chronicle.Storage.Events.Constraints;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;

namespace Cratis.Chronicle.Storage.MongoDB.Events.Constraints.for_ConstraintDefinitionSerializer;

public class when_running_the_mongodb_revision_contract : ConstraintDefinitionRevisionContract
{
    protected override IConstraintDefinition StoreAndRead(IConstraintDefinition definition) =>
        BsonSerializer.Deserialize<StoredConstraintDefinition>(new StoredConstraintDefinition($"{definition.Name}-v1", definition.Name.Value, 1, definition).ToBson()).Definition;
}
