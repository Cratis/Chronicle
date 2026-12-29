// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts;

namespace Cratis.Chronicle.Projections.for_Projection.when_processing_multiple_read_models;

public class and_an_item_added_to_an_order_is_delivered_twice : given.an_order_projection_grain_with_lines_joined_to_products
{
    IEnumerable<ExpandoObject> _result;

    async Task Because()
    {
        var product = await ProductRegistered(Kettle, "Kettle");
        var order = await OrderPlaced("Ada");
        var added = await ItemAddedToOrder(Kettle, 1);
        _result = await _grain.Process(EventStoreNamespaceName.Default, [product, order, added, added]);
    }

    [Fact] void should_increment_the_parent_counter_twice() => Convert.ToInt32(ReadModelFor(_result, Order)["ItemCount"]).ShouldEqual(2);
}
