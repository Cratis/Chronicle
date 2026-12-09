// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Grpc.Core;

namespace Cratis.Chronicle.Connections.for_CallDeadlineInterceptor;

public class when_the_call_fails_without_expiring : given.a_call_deadline_interceptor
{
    readonly RpcException _failure = new(new Status(StatusCode.Unavailable, string.Empty));
    Exception _error;

    async Task Because()
    {
        using var call = _interceptor.AsyncUnaryCall("request", Context(), (_, _) => Response(Task.FromException<string>(_failure)));
        _error = await Catch.Exception(() => call.ResponseAsync);
    }

    [Fact] void should_propagate_the_original_failure() => ReferenceEquals(_error, _failure).ShouldBeTrue();
}
