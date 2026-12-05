// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Sequences;
using Grpc.Core;

namespace Cratis.Chronicle.Connections.for_ChannelServiceConfig;

public class when_appending_many_without_an_idempotency_key : given.a_channel_to_an_unavailable_kernel
{
    Exception _error;

    async Task Because() => _error = await Catch.Exception(() => _sequences.AppendMany(new AppendManyRequest()));

    [Fact] void should_fail_as_unavailable() => ((RpcException)_error).StatusCode.ShouldEqual(StatusCode.Unavailable);
    [Fact] void should_send_it_once() => _kernel.Attempts.ShouldEqual(1);
}
