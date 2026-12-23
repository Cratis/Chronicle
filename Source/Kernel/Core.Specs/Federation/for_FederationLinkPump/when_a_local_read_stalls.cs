// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation.for_FederationLinkPump;

[PerFactSpecificationLifecycle]
public class when_a_local_read_stalls : given.a_dialing_link_pump
{
    [Theory]
    [InlineData("certificate serial")]
    [InlineData("subscriptions")]
    [InlineData("link settings")]
    async Task should_back_off_and_connect_once_the_read_recovers(string read)
    {
        var recovered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        switch (read)
        {
            case "certificate serial":
                _dialClients.SerialLookup = () => AfterRecovery(_dialClients.Serial);
                break;
            case "subscriptions":
                _subscriptions.Lookup = () => AfterRecovery<IReadOnlyList<FederationSubscription>>(_subscriptions.Subscriptions);
                break;
            case "link settings":
                _registry.GetBindings().Returns(_ => AfterRecovery<IReadOnlyList<FederationBindingState>>([_binding]));
                break;
        }

        var step = _dialPump.Step(CancellationToken.None);
        await _clock.WaitForPendingTimer();
        _clock.Advance(FederationConsumerTiming.LocalReadTimeout);
        var delay = await step.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
        var status = _status.GetBinding(_binding.Id).State;
        recovered.SetResult();
        await _dialPump.Step(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);

        (status, delay, _status.GetBinding(_binding.Id).State, _dialClients.Created)
            .ShouldEqual((FederationBindingStates.Backoff, (TimeSpan?)_timing.InitialBackoff, FederationBindingStates.Streaming, 1));

        async Task<T> AfterRecovery<T>(T result)
        {
            await recovered.Task;
            return result;
        }
    }

    [Fact]
    async Task should_propagate_owner_cancellation()
    {
        using var stopping = new CancellationTokenSource();
        var stalled = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        _dialClients.SerialLookup = () => stalled.Task;

        var step = Catch.Exception(() => _dialPump.Step(stopping.Token));
        await _clock.WaitForPendingTimer();
        await stopping.CancelAsync();
        var exception = await step.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);

        (exception is OperationCanceledException, _status.GetBinding(_binding.Id).State)
            .ShouldEqual((true, FederationBindingStates.Connecting));
        stalled.SetResult(null);
    }
}
