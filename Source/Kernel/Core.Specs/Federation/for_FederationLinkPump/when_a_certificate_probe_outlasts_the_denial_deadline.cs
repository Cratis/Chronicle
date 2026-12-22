// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Orleans.TestKit;
using Orleans.Timers;

namespace Cratis.Chronicle.Federation.for_FederationLinkPump;

public class when_a_certificate_probe_outlasts_the_denial_deadline : given.a_dialing_link_pump
{
    FederationConsumer _consumer;
    Func<CancellationToken, Task> _tick;
    TimeSpan? _dueTime;

    async Task Establish()
    {
        _pull.Enqueue(given.FakePull.WithStatus(FederatedEventBatchStatus.Denied));
        var timer = Substitute.For<IGrainTimer>();
        timer.When(_ => _.Change(Arg.Any<TimeSpan>(), Timeout.InfiniteTimeSpan)).Do(call =>
        {
            var dueTime = call.ArgAt<TimeSpan>(0);
            ArgumentOutOfRangeException.ThrowIfLessThan(dueTime, TimeSpan.Zero);
            _dueTime = dueTime;
        });
        var timers = Substitute.For<ITimerRegistry>();
        timers.RegisterGrainTimer(
            Arg.Any<IGrainContext>(),
            Arg.Any<Func<Func<CancellationToken, Task>, CancellationToken, Task>>(),
            Arg.Any<Func<CancellationToken, Task>>(),
            Arg.Any<GrainTimerCreationOptions>()).Returns(call =>
            {
                _tick = call.Arg<Func<CancellationToken, Task>>();
                _dueTime = call.Arg<GrainTimerCreationOptions>().DueTime;
                return timer;
            });

        var runtime = Substitute.For<IGrainRuntime>();
        runtime.TimerRegistry.Returns(timers);
        var silo = new TestKitSilo();
        silo.ServiceProvider.AddService(_registry);
        silo.ServiceProvider.AddService<IFederationStatus>(_status);
        silo.ServiceProvider.AddService<IFederationPullClientFactory>(_clients);
        silo.ServiceProvider.AddService<IFederationInbox>(_inbox);
        silo.ServiceProvider.AddService<IFederationSubscriptions>(_subscriptions);
        silo.ServiceProvider.AddService(_metrics);
        silo.ServiceProvider.AddService(_options);
        silo.ServiceProvider.AddService<ILogger<FederationLinkPump>>(NullLogger<FederationLinkPump>.Instance);
        silo.ServiceProvider.AddService<IFederationDialClientFactory>(_dialClients);
        silo.ServiceProvider.AddService(_pullService);
        silo.ServiceProvider.AddService<ILogger<FederationServeClient>>(NullLogger<FederationServeClient>.Instance);
        silo.ServiceProvider.AddService<TimeProvider>(_clock);
        var creator = new TestGrainCreator(runtime, silo.ReminderRegistry, silo.ServiceProvider);
        _consumer = (FederationConsumer)creator.CreateGrainInstance<FederationConsumer>(silo.GetOrAddGrainContext<FederationConsumer>(IdSpan.Create(_binding.Id)));
        await _consumer.OnActivateAsync(CancellationToken.None);
        await FireTimer();
    }

    async Task Because()
    {
        var serial = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var lookupStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _dialClients.SerialLookup = () =>
        {
            lookupStarted.TrySetResult();
            return serial.Task;
        };
        var probe = FireTimer();
        await lookupStarted.Task.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
        _clock.Advance(_timing.DeniedBackoff);
        serial.SetResult(_dialClients.Serial);
        await probe;
        await FireTimer();
    }

    void Destroy() => _consumer?.Dispose();

    [Fact] void should_resume_pulling() => _pull.Requests.Count.ShouldEqual(2);
    [Fact] void should_rearm_the_timer_for_the_next_poll() => _dueTime.ShouldEqual(_timing.PollInterval);

    Task FireTimer()
    {
        if (_dueTime is not { } dueTime)
        {
            return Task.CompletedTask;
        }

        _clock.Advance(dueTime);
        _dueTime = null;
        return _tick(CancellationToken.None);
    }
}
