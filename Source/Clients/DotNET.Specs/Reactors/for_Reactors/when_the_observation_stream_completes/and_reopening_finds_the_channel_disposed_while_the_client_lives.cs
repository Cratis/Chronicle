// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Observation;

namespace Cratis.Chronicle.Reactors.for_Reactors.when_the_observation_stream_completes;

public class and_reopening_finds_the_channel_disposed_while_the_client_lives : given.a_reactor_whose_stream_completes
{
    int _attempts;

    protected override IObservable<EventsToObserve> ReRegister()
    {
        _attempts++;
        if (_attempts == 3)
        {
            _reactors.Release();
        }

        throw new ObjectDisposedException("GrpcChannel");
    }

    async Task Because()
    {
        await CompleteTheStreamAndRunTheCapturedWork().WaitAsync(TimeSpan.FromSeconds(10));
    }

    [Fact] void should_keep_retrying_while_the_client_lives() => _attempts.ShouldEqual(3);
}
