// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Projections;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Projections;
using Cratis.Chronicle.Projections.ModelBound;
using Cratis.Serialization;

namespace Cratis.Chronicle.ReadModels.for_DecisionReads;

[PerFactSpecificationLifecycle]
public class when_admitting_a_hierarchy : given.a_decision_reader
{
    [Theory]
    [InlineData("root from", DecisionReadRefusalReason.Hierarchy, null)]
    [InlineData("root removal", DecisionReadRefusalReason.Hierarchy, null)]
    [InlineData("root nested", DecisionReadRefusalReason.Hierarchy, null)]
    [InlineData("grandchildren", DecisionReadRefusalReason.Hierarchy, null)]
    [InlineData("property parent key", DecisionReadRefusalReason.NotEventSourceKeyed, "orderId")]
    [InlineData("property parent key", DecisionReadRefusalReason.NotEventSourceKeyed, "$eventContext(eventStreamId)")]
    [InlineData("property parent key", DecisionReadRefusalReason.NotEventSourceKeyed, "$composite(id=orderId)")]
    [InlineData("property parent key", DecisionReadRefusalReason.NotEventSourceKeyed, "\"order\"")]
    [InlineData("property parent key", DecisionReadRefusalReason.NotEventSourceKeyed, "EventSourceId")]
    [InlineData("child key", DecisionReadRefusalReason.NotEventSourceKeyed, "EventSourceId")]
    [InlineData("nested key", DecisionReadRefusalReason.NotEventSourceKeyed, "orderId")]
    [InlineData("child key", DecisionReadRefusalReason.Hierarchy, "$composite(id=lineId)")]
    [InlineData("child key", DecisionReadRefusalReason.Hierarchy, "$eventContext(eventStreamId)")]
    [InlineData("child key", DecisionReadRefusalReason.Hierarchy, "$eventSourceType")]
    [InlineData("child key", DecisionReadRefusalReason.Hierarchy, "42")]
    [InlineData("child join", DecisionReadRefusalReason.Join, null)]
    [InlineData("child removal join", DecisionReadRefusalReason.Join, null)]
    [InlineData("child event property", DecisionReadRefusalReason.FromEventProperty, null)]
    [InlineData("derivatives", DecisionReadRefusalReason.Derivatives, null)]
    [InlineData("all subscriptions", DecisionReadRefusalReason.OpenEndedEventTypes, null)]
    [InlineData("root all", DecisionReadRefusalReason.Hierarchy, null)]
    [InlineData("child all", DecisionReadRefusalReason.Hierarchy, null)]
    [InlineData("nested children", DecisionReadRefusalReason.Hierarchy, null)]
    [InlineData("shared type", DecisionReadRefusalReason.Hierarchy, null)]
    [InlineData("different route", DecisionReadRefusalReason.Hierarchy, null)]
    [InlineData("stream scoped", DecisionReadRefusalReason.Hierarchy, null)]
    [InlineData("graph", DecisionReadRefusalReason.Hierarchy, null)]
    [InlineData("no types", DecisionReadRefusalReason.NoEventTypes, null)]
    [InlineData("comma in child type", DecisionReadRefusalReason.UnsupportedEventTypeId, null)]
    public void should_refuse_an_unsupported_shape(string shape, DecisionReadRefusalReason reason, string? expression)
    {
        var type = new Contracts.Events.EventType { Id = "line-added" };
        var from = new FromDefinition { Key = "lineId" };
        var lines = new ChildrenDefinition { IdentifiedBy = "id" };
        lines.From[type] = from;
        _definition.Children["lines"] = lines;
        _definition.From.Clear();
        switch (shape)
        {
            case "root from": _definition.From[type] = new(); break;
            case "root removal": _definition.RemovedWith[type] = new(); break;
            case "root nested": _definition.Nested["details"] = lines; break;
            case "grandchildren": lines.Children["notes"] = new(); break;
            case "property parent key": from.ParentKey = expression; break;
            case "nested key":
                _definition.Children.Clear();
                _definition.Nested["details"] = lines;
                from.Key = expression!;
                break;
            case "child key": from.Key = expression!; break;
            case "child join":
                _definition.From[type] = new(); // A join wins over the refusal for a root with its own types.
                lines.Join[type] = new();
                break;
            case "child removal join": lines.RemovedWithJoin[type] = new(); break;
            case "child event property": lines.FromEventProperty = new(); break;
            case "derivatives": _definition.FromEvery.Add(new()); break;
            case "all subscriptions": _definition.SubscribesToAllEvents = true; break;
            case "root all": _definition.All.Properties["value"] = "value"; break;
            case "child all": lines.All.Properties["value"] = "value"; break;
            case "nested children":
                _definition.Children.Clear();
                _definition.Nested["details"] = lines;
                lines.Children["notes"] = new();
                break;
            case "shared type": _definition.Children["otherLines"] = lines; break;
            case "different route": lines.RemovedWith[type] = new() { Key = "otherId" }; break;
            case "graph": _definition.Graph = new(); break;
            case "no types": lines.From.Clear(); break;
            case "comma in child type":
                lines.From.Clear();
                lines.From[new() { Id = "a,b" }] = from;
                break;
        }

        var admission = shape == "stream scoped" ? _reader.AdmitForStream<Model>() : _reader.Admit<Model>();

        admission.Reason.ShouldEqual(reason);
    }

    [Fact]
    public void should_admit_the_same_routes_from_model_bound_and_fluent_projections()
    {
        var naming = new CamelCaseNamingPolicy();
        var events = new EventTypesForSpecifications([typeof(ItemRecorded)]);
        var modelBound = new ModelBoundProjectionBuilder(naming, events).Build(typeof(Catalog));
        var fluent = new ProjectionBuilderFor<Catalog>("catalog", typeof(Catalog), naming, events, new());
        fluent.Children(model => model.Items, items => items
            .IdentifiedBy(item => item.Id)
            .From<ItemRecorded>(from => from.UsingKey(@event => @event.ItemId)));

        SetDefinitions(modelBound);
        var boundResult = _reader.Describe<Catalog>();
        SetDefinitions(fluent.Build());
        var fluentResult = new DecisionReads(_store, _projections, _schemas, new()).Describe<Catalog>();

        boundResult.Admission.IsAdmitted.ShouldBeTrue();
        fluentResult.Admission.IsAdmitted.ShouldBeTrue();
        var eventType = events.GetEventTypeFor(typeof(ItemRecorded)).Id;
        boundResult.EventTypes.Select(type => type.Id).ShouldEqual(new[] { eventType });
        fluentResult.EventTypes.Select(type => type.Id).ShouldEqual(new[] { eventType });
    }

    [EventType]
    public record ItemRecorded(string ItemId, string Name);

    public record Item(string Id, string Name);

    public record Catalog(string Id, [ChildrenFrom<ItemRecorded>(key: nameof(ItemRecorded.ItemId), identifiedBy: nameof(Item.Id), parentKey: "$eventSourceId")] IEnumerable<Item> Items);
}
