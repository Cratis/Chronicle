// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.Metrics;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Diagnostics;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.ReadModels;
using Cratis.Metrics;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.for_ProjectionPipelineManager.given;

public class a_silo_sweeping_idle_pipelines : a_sweepable_pipeline_manager
{
    readonly Meter _meter = new("pipeline-sweep-specs");
    readonly MeterListener _listener = new();
    ILifecycleObserver? _sweepLifecycle;
    TaskCompletionSource<int>? _tick;
    int _measurements;
    bool _stopped;

    protected int Measurements => Volatile.Read(ref _measurements);
    protected Action? OnGaugeRecording { get; set; }

    async Task Destroy()
    {
        await StopSweeping();
        _listener.Dispose();
        _meter.Dispose();
    }

    protected async Task StartSweeping()
    {
        var meter = Substitute.For<IMeter<ProjectionPipelineManager>>();
        meter.ActualMeter.Returns(_meter);
        _listener.InstrumentPublished = (instrument, listener) =>
        {
            if (instrument.Meter == _meter && instrument.Name == WellKnownMetricNames.ProjectionPipelines)
            {
                listener.EnableMeasurementEvents(instrument);
            }
        };
        _listener.SetMeasurementEventCallback<int>((_, count, _, _) =>
        {
            Interlocked.Increment(ref _measurements);
            var tick = Interlocked.Exchange(ref _tick, null);
            OnGaugeRecording?.Invoke();
            tick?.TrySetResult(count);
        });
        _listener.Start();

        var options = new ChronicleOptions { Telemetry = new() { MetricNames = MetricNames.Convention } };
        _manager = CreateManager(Substitute.For<IReadModelSinkProvenance>(), _time, meter, options);
        _catchup = new(_projections, _manager, _grainFactory, NullLogger<ProjectionCatchupHandler>.Instance);
        var lifecycle = Substitute.For<ISiloLifecycle>();
        lifecycle.Subscribe(Arg.Any<string>(), ServiceLifecycleStage.Active, Arg.Do<ILifecycleObserver>(observer => _sweepLifecycle = observer))
            .Returns(Substitute.For<IDisposable>());
        ((ILifecycleParticipant<ISiloLifecycle>)_manager).Participate(lifecycle);
        await _sweepLifecycle!.OnStart(CancellationToken.None);
        await _time.TimerCreated.WaitAsync(_deadline, TimeProvider.System);
    }

    protected async Task StopSweeping()
    {
        if (_sweepLifecycle is null || _stopped) return;
        _stopped = true;
        using var deadline = new CancellationTokenSource(_deadline, TimeProvider.System);
        await _sweepLifecycle.OnStop(deadline.Token);
    }

    protected Task<int> Tick()
    {
        var tick = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        Interlocked.Exchange(ref _tick, tick).ShouldBeNull();
        _time.Advance(ProjectionPipelineManager.SweepInterval);
        return tick.Task.WaitAsync(_deadline, TimeProvider.System);
    }

    protected async Task<int> AdvancePastIdleTimeout()
    {
        var count = await Tick();
        for (var elapsed = TimeSpan.Zero; elapsed < ProjectionPipelineManager.IdleTimeout; elapsed += ProjectionPipelineManager.SweepInterval)
        {
            count = await Tick();
        }
        return count;
    }
}
