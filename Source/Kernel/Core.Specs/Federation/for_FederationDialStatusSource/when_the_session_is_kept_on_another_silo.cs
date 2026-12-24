// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Federation.for_FederationDialStatusSource;

public class when_the_session_is_kept_on_another_silo : Specification
{
    FederationDialStatus _kept;
    FederationDialStatus _result;
    FederationDialStatus _fallback;

    async Task Because()
    {
        var exchanged = new FederationDialStatus(true, DateTimeOffset.UtcNow, null);
        var consumer = Substitute.For<IFederationConsumer>();
        consumer.GetDialStatus().Returns(exchanged);
        var grains = Substitute.For<IGrainFactory>();
        grains.GetGrain<IFederationConsumer>(FederationDial.BindingId).Returns(consumer);

        // This silo never saw the session, so what it holds itself is the empty status.
        var source = new FederationDialStatusSource(grains, new FederationStatus(), NullLogger<FederationDialStatusSource>.Instance);
        _kept = exchanged;
        _result = await source.Get();

        consumer.GetDialStatus().Returns<Task<FederationDialStatus>>(_ => throw new InvalidOperationException("silo gone"));
        _fallback = await source.Get();
    }

    [Fact] void should_report_what_the_consumer_that_keeps_the_session_recorded() => _result.ShouldEqual(_kept);
    [Fact] void should_fall_back_on_this_silos_own_record_when_the_consumer_cannot_be_asked() => _fallback.ShouldEqual(FederationDialStatus.None);
}
