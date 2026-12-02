// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.Metrics;

namespace Cratis.Chronicle.Server.for_KernelHostedServices;

public class when_a_silo_starts_without_reducers : given.a_silo_with_memory_metrics
{
    readonly List<Instrument> _publications = [];
    readonly List<Instrument> _samples = [];

    async Task Because()
    {
        using var listener = ListenForMemoryInstruments(_publications);
        listener.SetMeasurementEventCallback<long>((instrument, _, _, _) => _samples.Add(instrument));
        listener.Start();

        await StartSilo();
        listener.RecordObservableInstruments();
    }

    [Fact]
    void should_publish_all_process_instruments_and_no_budget_instruments() =>
        _publications.Select(instrument => instrument.Name).Order().ShouldEqual(new[]
        {
            "allocated", "available", "collections", "committed", "fragmentation", "gen2_collections", "generation_fragmentation",
            "generation_size", "heap_size", "load", "pause_duration", "pause_time_ratio", "working_set"
        }.Select(suffix => MemoryPrefix + suffix));

    [Theory]
    [InlineData("working_set", typeof(ObservableGauge<long>))]
    [InlineData("allocated", typeof(ObservableCounter<long>))]
    public void should_collect_one_sample_on_the_first_collection(string suffix, Type instrumentType) =>
        _samples.Count(instrument => instrument.Name == MemoryPrefix + suffix && instrument.GetType() == instrumentType).ShouldEqual(1);
}
