// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;
using Cratis.Serialization;

namespace Cratis.Chronicle.Projections.ModelBound.for_ModelBoundProjectionBuilder.when_building;

public class with_an_update_only_event : Specification
{
    [EventType]
    public record InvoiceRegistered(string Name);

    [EventType]
    public record PaymentRecorded(string InvoiceId, int Amount);

    [FromEvent<InvoiceRegistered>]
    [FromEvent<PaymentRecorded>(key: nameof(PaymentRecorded.InvoiceId), updateOnly: true)]
    public record Invoice(string Name, int Amount);

    [Fact]
    void should_limit_the_flag_to_the_marked_event()
    {
        var builder = new ModelBoundProjectionBuilder(new DefaultNamingPolicy(), new EventTypesForSpecifications([typeof(InvoiceRegistered), typeof(PaymentRecorded)]));
        var definition = builder.Build(typeof(Invoice));

        definition.From.Where(from => from.Value.UpdateOnly).Select(from => from.Key.Id).ShouldContainOnly(nameof(PaymentRecorded));
    }
}
