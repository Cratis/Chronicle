// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.Engine.Pipelines.for_ProjectionPipelineManager;

public class when_the_silo_stops : given.a_silo_sweeping_idle_pipelines
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_join_the_loop_without_running_another_pass(bool duringPass)
    {
        await StartSweeping();
        var pipeline = await _manager.GetFor(_store, _namespace, _projection);
        var beforeTick = Measurements;
        var passAtGauge = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var finishPass = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        if (duringPass)
        {
            OnGaugeRecording = () =>
            {
                passAtGauge.TrySetResult();
                finishPass.Task.WaitAsync(_deadline, TimeProvider.System).GetAwaiter().GetResult();
            };
        }

        var tick = duringPass ? Task.Run(Tick) : Task.FromResult(1);
        var stop = Task.CompletedTask;
        try
        {
            if (duringPass) await passAtGauge.Task.WaitAsync(_deadline, TimeProvider.System);
            stop = StopSweeping();
            if (duringPass)
            {
                stop.IsCompleted.ShouldBeFalse();
                _time.Advance(ProjectionPipelineManager.SweepInterval);
                Measurements.ShouldEqual(beforeTick + 1);
            }
        }
        finally
        {
            finishPass.TrySetResult();
            await stop;
            await tick;
        }

        _time.Advance(ProjectionPipelineManager.IdleTimeout + ProjectionPipelineManager.SweepInterval);
        Measurements.ShouldEqual(beforeTick + (duringPass ? 1 : 0));
        FindBinding().ShouldEqual(pipeline);
    }
}
