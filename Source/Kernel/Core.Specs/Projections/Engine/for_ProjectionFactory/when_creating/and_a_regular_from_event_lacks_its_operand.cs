// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Projections.Engine.for_ProjectionFactory.when_creating;

public class and_a_regular_from_event_lacks_its_operand : given.a_projection_with_payload_every_mappings
{
    Exception _error;

    void Establish() => _definition = _definition
        .WithFrom(_valueChanged, new(new Dictionary<PropertyPath, string> { ["total"] = "$add(amount)" }, PropertyExpression.NotSet, null));

    async Task Because() => _error = await Catch.Exception(() => Project(_valueChanged, new ExpandoObject()));

    [Fact] void should_fail() => _error.ShouldNotBeNull();
}
