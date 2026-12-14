// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;
using Cratis.Serialization;

namespace Cratis.Chronicle.Projections.for_FromBuilder;

public class when_building_an_update_only_from : Specification
{
    [EventType]
    public record PaymentRecorded(string InvoiceId);

    public record Invoice(string Id);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    void should_only_enable_update_only_when_requested(bool updateOnly)
    {
        var eventTypes = new EventTypesForSpecifications([typeof(PaymentRecorded)]);
        var builder = new ProjectionBuilderFor<Invoice>("invoice", typeof(Invoice), new DefaultNamingPolicy(), eventTypes, new());
        builder.From<PaymentRecorded>(from =>
        {
            if (updateOnly)
            {
                from.UpdateOnly();
            }
            from.UsingKey(payment => payment.InvoiceId);
        });

        builder.Build().From.Single().Value.UpdateOnly.ShouldEqual(updateOnly);
    }
}
