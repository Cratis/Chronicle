// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Reactors.for_ReactorDeliveryShutdown.when_disposing;

public class and_earlier_deliveries_have_ended : given.a_shutdown
{
    async Task Establish()
    {
        StartHandling(null);
        await Handle(TimeSpan.FromSeconds(3), () => Task.CompletedTask);
        await Catch.Exception(() => Handle(TimeSpan.FromSeconds(3), () => Task.FromException(new HandlerFailed())));
    }

    void Because() => Stop();

    [Fact] void should_not_shorten_the_wait_for_them() => _waitLimit.ShouldEqual(TimeSpan.FromSeconds(5));

    class HandlerFailed() : Exception("The handler failed");
}
