// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Dynamic;

namespace Cratis.Chronicle.Projections.Engine.for_ProjectionFactory.when_creating;

public class and_an_every_mapping_operand_is_not_a_number : given.a_projection_with_payload_every_mappings
{
    Exception _error;

    void Establish() => _definition = _definition.WithEveryProperty("total", "$add(amount)");

    async Task Because() => _error = await Catch.Exception(() => Project(_unrelated, new { amount = "many" }.AsExpandoObject()));

    [Fact] void should_fail() => _error.ShouldNotBeNull();
}
