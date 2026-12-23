// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.Federation.for_FederationInbox.when_getting_the_resume_point;

public class and_a_page_never_opens : given.an_inbox
{
    Exception? _exception;

    void Establish()
    {
        AddNonFederatedEvent(0);
        var stalled = new TaskCompletionSource<IEventCursor>(TaskCreationOptions.RunContinuationsAsynchronously);
        _openPage = _ => stalled.Task;
    }

    async Task Because()
    {
        var reading = Catch.Exception(() => _inbox.GetResumePoint(_binding));
        await _clock.WaitForPendingTimer();
        _clock.Advance(FederationConsumerTiming.LocalReadTimeout);
        _exception = await reading.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
    }

    [Fact] void should_report_a_timeout() => _exception.ShouldBeOfExactType<TimeoutException>();
}
