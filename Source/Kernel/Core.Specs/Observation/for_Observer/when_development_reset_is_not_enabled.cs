// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.DevelopmentTools;
using Cratis.Chronicle.EventSequences;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_development_reset_is_not_enabled : given.an_observer_with_subscription_for_specific_event_type
{
    Exception _error;

    void Establish()
    {
        // TestKit auto-mocks missing services; a normal silo returns null for an unregistered permission.
        var services = Substitute.For<IServiceProvider>();
        services.GetService(Arg.Any<Type>()).Returns(call =>
            call.Arg<Type>() == typeof(ObserverDevelopmentResetPermission) ? null : _silo.ServiceProvider.GetService(call.Arg<Type>()));
        ((TestGrainActivationContext)_silo.GetContextFromGrain(_observer)).ActivationServices = services;
    }

    async Task Because() => _error = await Xunit.Record.ExceptionAsync(_observer.ResetForDevelopment);

    [Fact] void should_refuse_the_reset() => _error.ShouldBeOfExactType<DevelopmentToolsNotAvailable>();
    [Fact] async Task should_keep_the_subscription() => (await _observer.IsSubscribed()).ShouldBeTrue();
    [Fact] async Task should_leave_live_delivery_connected() => await _appendedEventsQueues.DidNotReceive().Unsubscribe(Arg.Any<AppendedEventsQueueSubscription>());
    [Fact] void should_not_write_the_snapshot() => _storageStats.Writes.ShouldEqual(0);
}
