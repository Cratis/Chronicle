// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Projections.for_ProjectionsManager.when_registering;

[PerFactSpecificationLifecycle]
public class and_a_join_has_no_index : given.a_projections_manager_grain
{
    static readonly EventType _joined = new("CustomerRenamed", EventTypeGeneration.First);

    [Theory]
    [InlineData(TimeOfDayFormat.Text, "MongoDB", "", new[] { "customerId", "address.countryId", "lines.lineId", "lines.product.supplierId" })]
    [InlineData(TimeOfDayFormat.Text, "MongoDB", "customerId", new[] { "address.countryId", "lines.lineId", "lines.product.supplierId" })]
    [InlineData(TimeOfDayFormat.Text, "MongoDB", "lines.lineId", new[] { "customerId", "address.countryId", "lines.product.supplierId" })]
    [InlineData(TimeOfDayFormat.Date, "MongoDB", "", new string[0])]
    [InlineData(TimeOfDayFormat.Text, "InMemory", "", new string[0])]
    public async Task should_warn_once_for_each_property(TimeOfDayFormat timesOfDay, string sinkType, string indexed, string[] expected)
    {
        _readModelDefinitions =
        [
            CreateReadModelDefinition("orders") with
            {
                TimesOfDay = timesOfDay,
                Sink = new(SinkConfigurationId.None, sinkType),
                Indexes = indexed.Length == 0 ? [] : [new IndexDefinition(indexed)]
            }
        ];
        var definition = CreateDefinition("orders-projection", "orders") with
        {
            Join = JoinOn("customerId"),
            Nested = new Dictionary<PropertyPath, ChildrenDefinition> { ["address"] = Child(PropertyPath.Root, JoinOn("countryId")) },
            Children = new Dictionary<PropertyPath, ChildrenDefinition>
            {
                ["lines"] = Child("lineId", JoinOn("productId"), new Dictionary<PropertyPath, ChildrenDefinition> { ["product"] = Child(PropertyPath.Root, JoinOn("supplierId")) })
            }
        };

        await _grain.Register([definition]);
        await _grain.Register([definition]);

        Reported().Order().ToArray().ShouldEqual([.. expected.Order()]);
    }

    [Fact]
    public async Task should_not_warn_for_a_join_on_the_key()
    {
        _readModelDefinitions = [CreateReadModelDefinition("orders") with { TimesOfDay = TimeOfDayFormat.Text, Sink = new(SinkConfigurationId.None, WellKnownSinkTypes.MongoDB) }];

        await _grain.Register([CreateDefinition("orders-projection", "orders") with { Join = JoinOn("id") }]);

        Reported().ShouldBeEmpty();
    }

    string[] Reported() => _logger.ReceivedCalls()
        .Where(call => call.GetMethodInfo().Name == "Log")
        .Select(call => call.GetArguments()[2])
        .OfType<IEnumerable<KeyValuePair<string, object?>>>()
        .Select(state => state.ToLookup(field => field.Key, field => field.Value))
        .Where(state => state.Contains("Property"))
        .Select(state => state["Property"].First()!.ToString()!)
        .ToArray();

    static Dictionary<EventType, JoinDefinition> JoinOn(PropertyPath on) => new() { [_joined] = new(on, new Dictionary<PropertyPath, string>(), "$eventSourceId") };

    static ChildrenDefinition Child(PropertyPath identifiedBy, Dictionary<EventType, JoinDefinition> join, Dictionary<PropertyPath, ChildrenDefinition>? nested = null) => new(
        identifiedBy,
        new Dictionary<EventType, FromDefinition>(),
        join,
        new Dictionary<PropertyPath, ChildrenDefinition>(),
        new FromEveryDefinition(new Dictionary<PropertyPath, string>(), false),
        new Dictionary<EventType, RemovedWithDefinition>(),
        new Dictionary<EventType, RemovedWithJoinDefinition>(),
        Nested: nested);
}
