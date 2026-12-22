// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;
using Cratis.Chronicle.Keys;
using Cratis.Chronicle.Projections.ModelBound;
using Cratis.Chronicle.ReadModels;

namespace Cratis.Chronicle.Testing.ReadModels.for_ReadModelScenario;

public class when_projecting_update_only_events : Specification
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_not_create_an_instance_for_an_update_only_event(bool modelBound)
    {
        using var scenario = CreateScenario(modelBound);
        await scenario.Given.ForEventSource(EventSourceId.New()).Events(new OrderPaid(20));

        scenario.Instances.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_discard_an_update_to_a_placeholder_created_by_children(bool modelBound)
    {
        using var scenario = CreateScenario(modelBound);
        await scenario.Given.ForEventSource(EventSourceId.New())
            .Events(new LineAdded(Guid.NewGuid(), 1), new OrderPaid(20), new PrepaidOrderPlaced("Ada"));

        scenario.Instance!.AmountPaid.ShouldEqual(0);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_apply_an_update_to_an_initialized_instance(bool modelBound)
    {
        using var scenario = CreateScenario(modelBound);
        await scenario.Given.ForEventSource(EventSourceId.New())
            .Events(new LineAdded(Guid.NewGuid(), 1), new PrepaidOrderPlaced("Ada"), new OrderPaid(20));

        scenario.Instance!.AmountPaid.ShouldEqual(20);
    }

    static ReadModelScenario<Order> CreateScenario(bool modelBound)
    {
        var scenario = new ReadModelScenario<Order>();
        if (!modelBound)
        {
            scenario.WithProjection(builder => builder
                .From<PrepaidOrderPlaced>(from => from.Set(order => order.Customer).To(@event => @event.Customer))
                .From<OrderPaid>(from => from.UpdateOnly().Set(order => order.AmountPaid).To(@event => @event.AmountPaid))
                .Children(order => order.Lines, children => children
                    .IdentifiedBy(line => line.LineId)
                    .From<LineAdded>(from => from.UsingKey(@event => @event.LineId))));
        }

        return scenario;
    }

    [EventType]
    public record PrepaidOrderPlaced(string Customer);

    [EventType]
    public record OrderPaid(int AmountPaid);

    [EventType]
    public record LineAdded(Guid LineId, int Quantity);

    [Passive]
    [FromEvent<PrepaidOrderPlaced>]
    [FromEvent<OrderPaid>(updateOnly: true)]
    public record Order(
        [Key] Guid Id,
        string Customer,
        int AmountPaid,
        [ChildrenFrom<LineAdded>(key: nameof(LineAdded.LineId))] IEnumerable<OrderLine> Lines);

    public record OrderLine([Key] Guid LineId, int Quantity);
}
