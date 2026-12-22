// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Server.for_GlobalExceptionHandler.when_handling_an_unexpected_failure;

public class and_the_request_was_cancelled : given.a_global_exception_handler
{
    CancellationTokenSource _aborted;

    void Establish()
    {
        _aborted = new();
        _aborted.Cancel();
        _context.RequestAborted = _aborted.Token;
    }

    async Task Because() => _handled = await _handler.TryHandleAsync(_context, new OperationCanceledException(_aborted.Token), CancellationToken.None);

    [Fact] void should_leave_it_to_the_middleware() => _handled.ShouldBeFalse();
    [Fact] void should_not_answer_with_an_internal_server_error() => _context.Response.StatusCode.ShouldNotEqual(500);
    [Fact] void should_not_write_a_body() => _body.Length.ShouldEqual(0);

    void Destroy() => _aborted.Dispose();
}
