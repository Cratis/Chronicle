// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Clients;

namespace Cratis.Chronicle.Connections.for_ChronicleConnection.given;

/// <summary>
/// A connection that was established although asking the kernel for its capabilities failed with a tolerated error.
/// </summary>
public class a_connection_whose_compatibility_check_was_not_answered : a_connection_with_several_endpoints
{
    protected int _checks;
    protected TaskCompletionSource _repeated;
    protected Func<Task<CompatibilityResponse>> _repeatAnswer;

    protected override bool SkipCompatibilityCheck => false;
    protected override IReadOnlyList<ChronicleServerAddress> Servers => [_a];

    async Task Establish()
    {
        _repeated = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _repeatAnswer = () => Answer("first");
        _streams[_a] = Healthy;
        _compatibility[_a] = () =>
        {
            if (Interlocked.Increment(ref _checks) == 1)
            {
                return Task.FromException<CompatibilityResponse>(Unavailable());
            }

            var answer = _repeatAnswer();
            _repeated.TrySetResult();
            return answer;
        };

        await StartConnecting().WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
    }

    protected async Task AdvanceToTheRepeat()
    {
        _time.Advance(TimeSpan.FromSeconds(1));
        await _repeated.Task.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
    }

    protected static Task<CompatibilityResponse> Answer(string capability) =>
        Task.FromResult(new CompatibilityResponse { IsCompatible = true, Capabilities = [capability] });
}
