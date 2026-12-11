// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Kernel.Integration.Branches.for_Branches.when_making_a_round_trip;
using Cratis.Chronicle.Projections;

namespace Cratis.Chronicle.Kernel.Integration.Branches.for_Branches.when_reading_a_read_model;

/// <summary>
/// Projects the price of a product.
/// </summary>
public class ProductProjection : IProjectionFor<Product>
{
    /// <inheritdoc/>
    public void Define(IProjectionBuilderFor<Product> builder) => builder
        .From<PriceChanged>(from => from.Set(model => model.Price).To(@event => @event.Price));
}
