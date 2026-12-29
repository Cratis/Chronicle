// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.for_ChangeSignal;

/// <summary>
/// A change recorded before the signal is armed again belongs to the read that follows, so it does not end the next wait.
/// </summary>
public class when_nothing_changes : Specification
{
    ChangeSignal _signal;
    bool _endedBeforeTheTimeout;

    void Establish()
    {
        _signal = new();
        _signal.Set();
        _signal.Arm();
    }

    async Task Because()
    {
        var wait = _signal.WaitForChange(TimeSpan.FromMilliseconds(300), TimeProvider.System, CancellationToken.None);
        try
        {
            await wait.WaitAsync(TimeSpan.FromMilliseconds(100));
            _endedBeforeTheTimeout = true;
        }
        catch (TimeoutException)
        {
            _endedBeforeTheTimeout = false;
        }

        await wait;
    }

    [Fact] void should_not_end_before_the_timeout() => _endedBeforeTheTimeout.ShouldBeFalse();
}
