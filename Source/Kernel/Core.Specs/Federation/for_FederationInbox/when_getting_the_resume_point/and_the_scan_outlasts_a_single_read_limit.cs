// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Threading.Channels;

namespace Cratis.Chronicle.Federation.for_FederationInbox.when_getting_the_resume_point;

public class and_the_scan_outlasts_a_single_read_limit : given.an_inbox
{
    readonly Channel<TaskCompletionSource> _opening = Channel.CreateUnbounded<TaskCompletionSource>();
    FederationResumePoint? _resumePoint;

    void Establish()
    {
        AddFederatedEvent(0, "remote", 42, _binding.LogicalSource);
        AddNonFederatedEvent(300);
        _openPage = async cursor =>
        {
            var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            await _opening.Writer.WriteAsync(release);
            await release.Task;
            return cursor;
        };
    }

    async Task Because()
    {
        var reading = _inbox.GetResumePoint(_binding);
        for (var page = 0; page < 2; page++)
        {
            var release = await _opening.Reader.ReadAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
            await _clock.WaitForPendingTimer(_clock.GetTimestamp());
            _clock.Advance(TimeSpan.FromSeconds(20));
            release.SetResult();
        }

        _resumePoint = await reading.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
    }

    [Fact] void should_find_the_resume_point() => _resumePoint.ShouldEqual(new FederationResumePoint("remote", 42));
}
