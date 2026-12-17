// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Integration.Projections.Scenarios.when_updating_only_existing_rows;

public class InvoiceProjection : IProjectionFor<Invoice>
{
    public void Define(IProjectionBuilderFor<Invoice> builder) => builder
        .From<InvoiceRegistered>(from => from
            .UsingKey(@event => @event.InvoiceId)
            .Set(model => model.Name).To(@event => @event.Name))
        .From<PaymentRecorded>(from => from
            .UpdateOnly()
            .UsingKey(@event => @event.InvoiceId)
            .Set(model => model.Amount).To(@event => @event.Amount)
            .Set(model => model.PaymentMethodId).To(@event => @event.PaymentMethodId))
        .Join<PaymentMethodRegistered>(join => join
            .On(model => model.PaymentMethodId)
            .Set(model => model.PaymentMethodLabel).To(@event => @event.Label))
        .FromEvery(every => every.Set(model => model.LastSource).ToEventSourceId())
        .RemovedWith<InvoiceRemoved>();
}
