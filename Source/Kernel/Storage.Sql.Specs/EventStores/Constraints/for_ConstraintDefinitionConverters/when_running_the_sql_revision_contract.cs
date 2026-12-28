// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events.Constraints;
using Cratis.Chronicle.Storage.Events.Constraints;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Constraints.for_ConstraintDefinitionConverters;

public class when_running_the_sql_revision_contract : ConstraintDefinitionRevisionContract
{
    protected override IConstraintDefinition StoreAndRead(IConstraintDefinition definition) => definition.ToSql(1).ToKernel();
}
