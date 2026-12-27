// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.for_InMemorySink;

public class when_storing_times_of_day_at_full_precision : Specification
{
    readonly TimeOnly _time = new(new TimeSpan(0, 8, 30, 12, 123).Ticks + 4567);
    InMemorySink _sink;
    IDictionary<string, object?> _read;

    async Task Because()
    {
        var schema = JsonSchema.FromJson("""{"type":"object","properties":{"id":{"type":"string"},"time":{"type":"string","format":"time"}}}""");
        var definition = new ReadModelDefinition(
            "schedule", "schedule", "Schedule", ReadModelOwner.Client, ReadModelSource.Code, ReadModelObserverType.Projection,
            "schedule-projection", new SinkDefinition(SinkConfigurationId.None, WellKnownSinkTypes.InMemory),
            new Dictionary<ReadModelGeneration, JsonSchema> { [ReadModelGeneration.First] = schema }, [])
        {
            TimesOfDay = TimeOfDayFormat.Text
        };
        ISinkFactory factory = new InMemorySinkFactory(new TypeFormats());
        await factory.EnsureCanKeepTimesOfDayAsText("store", "namespace", definition, SinkName.Default);
        _sink = (InMemorySink)factory.CreateFor("store", "namespace", definition);
        var key = new Key("opening", ArrayIndexers.NoIndexers);
        var changeset = Substitute.For<IChangeset<AppendedEvent, ExpandoObject>>();
        changeset.InitialState.Returns(new ExpandoObject());
        changeset.Changes.Returns([new PropertiesChanged<ExpandoObject>(new ExpandoObject(), [new PropertyDifference("time", null, _time)])]);
        (await _sink.ApplyChanges(key, changeset, 1UL)).ShouldBeEmpty();
        _read = (await _sink.FindOrDefault(key))!;
    }

    void Destroy() => _sink?.Dispose();

    [Fact] void should_accept_the_format_and_preserve_all_seven_decimals() => ((TimeOnly)_read["time"]!).ShouldEqual(_time);
}
