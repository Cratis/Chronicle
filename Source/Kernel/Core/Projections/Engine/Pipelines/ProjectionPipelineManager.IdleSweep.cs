// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using Cratis.Chronicle.Diagnostics.OpenTelemetry.Tracing;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Projections.Engine.Pipelines;

public partial class ProjectionPipelineManager
{
    [SuppressMessage("Design", "CA1033", Justification = "Lifecycle participation is a silo implementation detail, not a public extension point.")]
    void ILifecycleParticipant<ISiloLifecycle>.Participate(ISiloLifecycle lifecycle)
    {
        CancellationTokenSource? stop = null;
        Task? loop = null;
        lifecycle.Subscribe(nameof(ProjectionPipelineManager), ServiceLifecycleStage.Active, Start, Stop);

        Task Start(CancellationToken cancellationToken)
        {
            if (loop is not null) return Task.CompletedTask;
            cancellationToken.ThrowIfCancellationRequested();
            stop = new CancellationTokenSource();
            var token = stop.Token;
            loop = DetachedExecution.Run(() => SweepOnTicks(token));
            return Task.CompletedTask;
        }

        async Task Stop(CancellationToken cancellationToken)
        {
            if (stop is null || loop is null) return;
            using var cancellation = stop;
            stop = null;
            await cancellation.CancelAsync();
            await loop.WaitAsync(cancellationToken);
        }
    }

    [LoggerMessage(LogLevel.Warning, "Sweeping idle projection pipelines failed")]
    static partial void IdleSweepFailed(ILogger logger, Exception exception);

    async Task SweepOnTicks(CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(SweepInterval, _time);
        var logger = loggerFactory.CreateLogger<ProjectionPipelineManager>();
        try
        {
            while (await timer.WaitForNextTickAsync(cancellationToken))
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    SweepIdle();
                }
                catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
                {
                    IdleSweepFailed(logger, exception);
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // The silo is stopping.
        }
    }
}
