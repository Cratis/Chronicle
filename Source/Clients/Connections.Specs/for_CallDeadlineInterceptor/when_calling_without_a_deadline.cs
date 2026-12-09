// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Grpc.Core;

namespace Cratis.Chronicle.Connections.for_CallDeadlineInterceptor;

public class when_calling_without_a_deadline : given.a_call_deadline_interceptor
{
    CancellationTokenSource _caller;

    void Establish() => _caller = new();

    void Because()
    {
        using var call = _interceptor.AsyncUnaryCall("request", Context(new CallOptions(cancellationToken: _caller.Token)), StartCall);
    }

    void Destroy() => _caller.Dispose();

    [Fact] void should_give_the_transport_a_deadline_sixty_seconds_from_now() => _transportOptions.Deadline.ShouldEqual(_time.GetUtcNow().UtcDateTime.AddSeconds(60));
    [Fact] void should_keep_the_callers_cancellation_token() => _transportOptions.CancellationToken.ShouldEqual(_caller.Token);
}
