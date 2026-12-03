// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.Engine.Pipelines.for_ProjectionPipelineManager;

public class when_no_more_pipelines_bind : given.a_silo_sweeping_idle_pipelines
{
    [Fact]
    public async Task should_expire_the_binding_and_lower_the_gauge_after_the_observed_idle_timeout()
    {
        await StartSweeping();
        IProjectionPipelineManager managerUsedForDelivery = _manager;
        var pipeline = await managerUsedForDelivery.GetFor(_store, _namespace, _projection);

        for (var elapsed = TimeSpan.Zero; elapsed < ProjectionPipelineManager.IdleTimeout; elapsed += ProjectionPipelineManager.SweepInterval)
        {
            (await Tick()).ShouldEqual(1);
            FindBinding().ShouldEqual(pipeline);
        }

        (await Tick()).ShouldEqual(0);
        FindBinding().ShouldBeNull();
    }
}
