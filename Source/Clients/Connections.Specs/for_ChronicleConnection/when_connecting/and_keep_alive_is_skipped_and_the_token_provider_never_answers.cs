// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Connections.for_ChronicleConnection.when_connecting;

public class and_keep_alive_is_skipped_and_the_token_provider_never_answers : given.a_connection_with_several_endpoints
{
    readonly TaskCompletionSource<string?> _never = new(TaskCreationOptions.RunContinuationsAsynchronously);
    Exception? _error;

    protected override IReadOnlyList<ChronicleServerAddress> Servers => [_a];
    protected override bool SkipKeepAlive => true;
    protected override ITokenProvider TokenProvider { get; } = Substitute.For<ITokenProvider>();

    void Establish() => TokenProvider.GetAccessToken(Arg.Any<CancellationToken>()).Returns(_never.Task);

    async Task Because()
    {
        var connecting = StartConnecting();
        await _time.WhenNextTimer();
        _time.Advance(TimeSpan.FromSeconds(ConnectTimeoutSeconds));
        _error = await Catch.Exception(() => connecting.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System));
    }

    [Fact] void should_fail_the_caller_with_a_connection_timeout() => _error.ShouldBeOfExactType<ConnectionTimedOut>();
    [Fact] void should_not_be_connected() => _isConnected.ShouldBeFalse();
    [Fact] void should_not_open_a_channel() => _handlers.ShouldBeEmpty();
}
