// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Threading.Channels;
using Cratis.Chronicle.Contracts.Federation;

namespace Cratis.Chronicle.Federation.for_FederationServeService;

public class when_a_newer_connection_supersedes_the_session_while_a_batch_is_in_flight : given.a_serve_service
{
    ServePullRequest _lastFrame;

    async Task Establish()
    {
        await SetPolicy("acme", FederationDirection.AcceptorInbound);
        _presented = await Issued("acme");
    }

    async Task Because()
    {
        var answers = Channel.CreateUnbounded<ServeBatch>();
        using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        await using var enumerator = _service.Serve(answers.Reader.ReadAllAsync(cancellation.Token), cancellation.Token).GetAsyncEnumerator(cancellation.Token);
        if (!await enumerator.MoveNextAsync())
        {
            return;
        }

        var request = enumerator.Current;
        await _sessions["acme"].Open("newer");
        await answers.Writer.WriteAsync(Answer(request, "customer-store", 0, 1, 2), cancellation.Token);
        answers.Writer.Complete();

        while (await enumerator.MoveNextAsync())
        {
            _lastFrame = enumerator.Current;
            if (_lastFrame.Status == FederatedEventBatchStatus.Denied)
            {
                break;
            }
        }
    }

    [Fact] void should_not_append_the_answer_of_the_superseded_connection() => _inbox.Appended.ShouldBeEmpty();
    [Fact] void should_deny_the_older_connection() => (_lastFrame?.Status == FederatedEventBatchStatus.Denied).ShouldBeTrue();
}
