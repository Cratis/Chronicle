// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.Sinks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_SinkFactory;

public class when_schema_mode_is_verify : Specification
{
    ServiceProvider _services;
    ReadModelDefinition _definition;
    Exception _dateFailure;
    Exception _textFailure;

    void Establish()
    {
        // No database service is registered: neither registration check may reach it.
        _services = new ServiceCollection()
            .AddSingleton(Options.Create(new ChronicleOptions { Storage = new() { SchemaMode = SchemaMode.Verify } }))
            .BuildServiceProvider();
        _definition = new(
            "orders",
            "orders",
            "Orders",
            ReadModelOwner.Client,
            ReadModelSource.Code,
            ReadModelObserverType.Projection,
            "orders",
            new SinkDefinition(SinkConfigurationId.None, WellKnownSinkTypes.MongoDB),
            new Dictionary<ReadModelGeneration, JsonSchema> { [ReadModelGeneration.First] = new JsonSchema() },
            []);
    }

    async Task Because()
    {
        ISinkFactory factory = new SinkFactory(_services, new TypeFormats());
        _dateFailure = await Catch.Exception(() => factory.EnsureCanKeepTimesOfDayAsText("store", "namespace", _definition, SinkName.Default));
        _textFailure = await Catch.Exception(() => factory.EnsureCanKeepTimesOfDayAsText(
            "store", "namespace", _definition with { TimesOfDay = TimeOfDayFormat.Text }, SinkName.Default));
    }

    Task Destroy() => _services.DisposeAsync().AsTask();

    [Fact] void should_accept_the_default_date_format_without_a_database() => _dateFailure.ShouldBeNull();
    [Fact] void should_refuse_text_without_a_database() => _textFailure.ShouldBeOfExactType<TimesOfDayAsTextRefused>();
}
