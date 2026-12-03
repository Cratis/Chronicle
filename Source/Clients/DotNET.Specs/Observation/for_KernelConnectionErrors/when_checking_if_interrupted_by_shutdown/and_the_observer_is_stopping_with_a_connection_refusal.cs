// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Grpc.Core;

namespace Cratis.Chronicle.Observation.for_KernelConnectionErrors.when_checking_if_interrupted_by_shutdown;

public class and_the_observer_is_stopping_with_a_connection_refusal : Specification
{
    bool _interruptedByShutdown;

    void Because() => _interruptedByShutdown = new RpcException(new Status(StatusCode.PermissionDenied, "The connection is not available to the caller."))
        .IsInterruptedByShutdown(new CancellationToken(true));

    [Fact] void should_not_treat_the_refusal_as_a_shutdown_interruption() => _interruptedByShutdown.ShouldBeFalse();
}
