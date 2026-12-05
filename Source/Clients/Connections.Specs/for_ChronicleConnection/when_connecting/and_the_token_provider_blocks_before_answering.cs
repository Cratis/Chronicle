// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Connections.for_ChronicleConnection.when_connecting;

public class and_the_token_provider_blocks_before_answering : given.a_connection_with_several_endpoints
{
    readonly ManualResetEventSlim _released = new();
    readonly TaskCompletionSource _entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
    int _requests;

    protected override ITokenProvider TokenProvider { get; } = Substitute.For<ITokenProvider>();

    void Establish()
    {
        // The first request blocks the calling thread before it returns a task at all. The next endpoint can get a token.
        TokenProvider.GetAccessToken(Arg.Any<CancellationToken>()).Returns(_ =>
        {
            if (Interlocked.Increment(ref _requests) == 1)
            {
                _entered.TrySetResult();
                _released.Wait(TimeSpan.FromSeconds(30));
            }

            return Task.FromResult<string?>("node-b-token");
        });
        _streams[_b] = Healthy;
    }

    async Task Because()
    {
        try
        {
            var connecting = StartConnecting().WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
            await _entered.Task.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
            await _time.WhenNextTimer();
            _time.Advance(TimeSpan.FromSeconds(5));
            await connecting;
        }
        finally
        {
            _released.Set();
        }
    }

    [Fact] void should_only_open_a_channel_for_the_next_endpoint() => _handlers.Count.ShouldEqual(1);
    [Fact] void should_connect_to_the_next_endpoint() => _servedBy.ShouldContainOnly(_b);
    [Fact] void should_be_connected() => _isConnected.ShouldBeTrue();
}
