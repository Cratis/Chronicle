// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Server.for_GlobalExceptionHandler.when_handling_an_unexpected_failure;

public class and_the_request_was_rejected_as_malformed : given.a_global_exception_handler
{
    JsonElement _problem;

    async Task Because()
    {
        _handled = await _handler.TryHandleAsync(_context, new BadHttpRequestException(SecretMessage, StatusCodes.Status413PayloadTooLarge), CancellationToken.None);
        _problem = JsonSerializer.Deserialize<JsonElement>(Body());
    }

    [Fact] void should_handle_it() => _handled.ShouldBeTrue();
    [Fact] void should_keep_the_client_error_status() => _context.Response.StatusCode.ShouldEqual(StatusCodes.Status413PayloadTooLarge);
    [Fact] void should_carry_the_status_in_the_problem() => _problem.GetProperty("status").GetInt32().ShouldEqual(StatusCodes.Status413PayloadTooLarge);
    [Fact] void should_carry_the_trace_id() => _problem.GetProperty("traceId").GetString().ShouldEqual("the-trace-id");
    [Fact] void should_not_reveal_the_exception_message() => Body().Contains(SecretMessage).ShouldBeFalse();
    [Fact] void should_not_log_it_as_an_error() => LogCallsAt(LogLevel.Error).ShouldEqual(0);
}
