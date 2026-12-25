// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.for_ProjectionPipeline.when_a_from_event_sets_the_join_property;

public class and_two_joins_write_the_same_property : given.an_order_joined_to_its_customer
{
    static readonly Dictionary<PropertyPath, string> _name = new() { ["customerName"] = "name" };

    protected override PropertyExpression OrderKey => "customerId";

    protected override IReadOnlyDictionary<PropertyPath, string> OrderProperties => new Dictionary<PropertyPath, string>
    {
        ["id"] = "customerId",
        ["customerId"] = "customerId"
    };

    protected override IReadOnlyDictionary<EventType, JoinDefinition> Joins => new Dictionary<EventType, JoinDefinition>
    {
        [_customerRegistered] = new("id", _name, PropertyExpression.NotSet),
        [_customerRenamed] = new("customerId", _name, PropertyExpression.NotSet)
    };

    async Task Establish()
    {
        await CustomerRegistered(FirstCustomer, "Ada");
        await CustomerRenamed(FirstCustomer, "Grace");
    }

    Task Because() => OrderPlaced(FirstCustomer);

    [Fact] void should_keep_the_value_of_the_join_declared_last() => StoredOrder(FirstCustomer)["customerName"].ShouldEqual("Grace");
}
