// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Connections.for_ChronicleConnection.when_connecting;

public class and_the_token_provider_never_answers : given.a_connection_with_several_endpoints
{
    readonly TaskCompletionSource<string?> _never = new(TaskCreationOptions.RunContinuationsAsynchronously);

    protected override ITokenProvider TokenProvider { get; } = Substitute.For<ITokenProvider>();

    void Establish()
    {
        // The first endpoint's request never completes, even on cancellation. The next endpoint can get a token.
        TokenProvider.GetAccessToken(Arg.Any<CancellationToken>()).Returns(_never.Task, Task.FromResult<string?>("node-b-token"));
        _streams[_b] = Healthy;
    }

    async Task Because()
    {
        var connecting = StartConnecting();
        await _time.WhenNextTimer();
        _time.Advance(TimeSpan.FromSeconds(5));
        await connecting.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
    }

    [Fact] void should_only_open_a_channel_for_the_next_endpoint() => _handlers.Count.ShouldEqual(1);
    [Fact] void should_connect_to_the_next_endpoint() => _servedBy.ShouldContainOnly(_b);
    [Fact] void should_be_connected() => _isConnected.ShouldBeTrue();
}
