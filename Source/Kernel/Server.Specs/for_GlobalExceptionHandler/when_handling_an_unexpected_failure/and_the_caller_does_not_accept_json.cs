// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Chronicle.Server.for_GlobalExceptionHandler.when_handling_an_unexpected_failure;

public class and_the_caller_does_not_accept_json : given.a_global_exception_handler
{
    JsonElement _problem;

    async Task Because()
    {
        _context.Request.Headers.Accept = "text/html";
        _handled = await _handler.TryHandleAsync(_context, new InvalidOperationException(SecretMessage), CancellationToken.None);
        _problem = JsonSerializer.Deserialize<JsonElement>(Body());
    }

    [Fact] void should_handle_it() => _handled.ShouldBeTrue();
    [Fact] void should_answer_with_an_internal_server_error() => _context.Response.StatusCode.ShouldEqual(500);
    [Fact] void should_answer_with_problem_details() => _context.Response.ContentType.ShouldEqual("application/problem+json");
    [Fact] void should_carry_the_trace_id() => _problem.GetProperty("traceId").GetString().ShouldEqual("the-trace-id");
    [Fact] void should_carry_a_type() => _problem.GetProperty("type").GetString().ShouldNotBeNull();
    [Fact] void should_not_reveal_the_exception_message() => Body().Contains(SecretMessage).ShouldBeFalse();
}
