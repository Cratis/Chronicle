// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Sequences;
using Grpc.Core.Interceptors;
using Grpc.Net.Client;
using ProtoBuf.Grpc.Client;

namespace Cratis.Chronicle.Connections.for_ChannelServiceConfig;

public class when_an_unkeyed_append_expires : Specification
{
    given.a_kernel_reporting_an_expired_call _kernel;
    GrpcChannel _channel;
    IEventSequences _sequences;
    Exception _error;

    void Establish()
    {
        _kernel = new();
        _channel = GrpcChannel.ForAddress("http://localhost", new GrpcChannelOptions
        {
            HttpHandler = _kernel,
            DisposeHttpClient = true,
            ServiceConfig = ChannelServiceConfig.Create()
        });
        _sequences = _channel.Intercept(new CallDeadlineInterceptor(CallDeadlineInterceptor.DefaultDeadline, TimeProvider.System))
            .CreateGrpcService<IEventSequences>();
    }

    async Task Because() => _error = await Catch.Exception(() => _sequences.Append(new AppendRequest()));

    void Destroy() => _channel.Dispose();

    [Fact] void should_report_the_expired_call() => _error.ShouldBeOfExactType<CallDeadlineExceeded>();
    [Fact] void should_send_the_append_once() => _kernel.Attempts.ShouldEqual(1);
}
