// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation.for_FederationRegistry;

public class when_catch_up_stalls_after_a_batch : given.a_federation_registry
{
    Exception? _exception;
    IReadOnlyList<FederationBindingState> _bindings;

    void Establish()
    {
        Seed("first", new FederationPeerBound("first-service", "https://peer.example.com:35100", _pin, "client-cert", "orders", "Default", "local-orders", "Default", FederationOrigin.Runtime));
        Seed("second", new FederationPeerBound("second-service", "https://peer.example.com:35100", _pin, "client-cert", "sales", "Default", "local-sales", "Default", FederationOrigin.Runtime));
    }

    async Task Because()
    {
        var clock = new given.TimerClock();
        using var registry = CreateRegistry(clock);
        _exception = await TimeOutAfterFirstBatch(() => registry.GetBindings(), clock);
        _bindings = await registry.GetBindings().WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
    }

    [Fact] void should_report_a_timeout() => _exception.ShouldBeOfExactType<TimeoutException>();
    [Fact] void should_return_both_bindings_on_retry() => _bindings.Select(_ => _.Id).ToArray().ShouldEqual(["first", "second"]);
}
