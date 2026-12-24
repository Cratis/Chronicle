// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Server.for_KernelRun.given;

/// <summary>
/// Ends the start of a silo at one lifecycle stage.
/// </summary>
/// <param name="stage">The stage to end the start at.</param>
/// <param name="end">What to do there.</param>
/// <param name="stopped">What to do when the lifecycle stops that stage.</param>
public class a_silo_that_ends_starting(int stage, Func<CancellationToken, Task> end, Action stopped) : ILifecycleParticipant<ISiloLifecycle>
{
    /// <inheritdoc/>
    public void Participate(ISiloLifecycle lifecycle) => lifecycle.Subscribe(nameof(a_silo_that_ends_starting), stage, end, _ =>
    {
        stopped();
        return Task.CompletedTask;
    });
}
