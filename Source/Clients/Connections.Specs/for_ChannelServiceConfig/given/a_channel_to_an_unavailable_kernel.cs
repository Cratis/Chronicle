// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Sequences;
using Grpc.Net.Client;
using ProtoBuf.Grpc.Client;

namespace Cratis.Chronicle.Connections.for_ChannelServiceConfig.given;

public class a_channel_to_an_unavailable_kernel : Specification
{
    internal an_unavailable_kernel _kernel;
    protected IEventSequences _sequences;
    GrpcChannel _channel;

    void Establish()
    {
        _kernel = new an_unavailable_kernel();
        _channel = GrpcChannel.ForAddress("http://localhost", new GrpcChannelOptions
        {
            HttpHandler = _kernel,
            DisposeHttpClient = true,
            ServiceConfig = ChannelServiceConfig.Create()
        });
        _sequences = _channel.CreateGrpcService<IEventSequences>();
    }

    void Destroy() => _channel.Dispose();
}
