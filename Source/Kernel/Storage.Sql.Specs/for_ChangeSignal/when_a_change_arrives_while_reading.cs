// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.for_ChangeSignal;

/// <summary>
/// A change signalled after the signal was armed for a read ends the wait that follows that read.
/// </summary>
public class when_a_change_arrives_while_reading : Specification
{
    ChangeSignal _signal;
    bool _waitEnded;

    void Establish()
    {
        _signal = new();
        _signal.Arm();
        _signal.Set();
    }

    async Task Because()
    {
        await _signal.WaitForChange(TimeSpan.FromMinutes(5), TimeProvider.System, CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(10));
        _waitEnded = true;
    }

    [Fact] void should_end_the_wait_without_waiting_out_the_timeout() => _waitEnded.ShouldBeTrue();
}
