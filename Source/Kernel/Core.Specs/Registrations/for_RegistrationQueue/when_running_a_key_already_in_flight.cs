// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Registrations.for_RegistrationQueue;

public class when_running_a_key_already_in_flight : Specification
{
    bool _leaderJoined;
    bool _followerJoined;

    async Task Because()
    {
        var queue = new RegistrationQueue(1, TimeSpan.FromSeconds(20), TimeSpan.FromSeconds(1), TimeProvider.System);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var leader = queue.Run("same", _ => release.Task, CancellationToken.None, out _leaderJoined);
        var follower = queue.Run("same", _ => throw new InvalidOperationException(), CancellationToken.None, out _followerJoined);
        release.SetResult();
        await Task.WhenAll(leader, follower);
    }

    [Fact] void should_report_the_first_caller_as_the_leader() => _leaderJoined.ShouldBeFalse();
    [Fact] void should_report_the_second_caller_as_joined() => _followerJoined.ShouldBeTrue();
}
