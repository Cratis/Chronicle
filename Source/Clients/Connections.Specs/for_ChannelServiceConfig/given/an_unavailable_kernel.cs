// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using System.Net.Http.Headers;

namespace Cratis.Chronicle.Connections.for_ChannelServiceConfig.given;

internal sealed class an_unavailable_kernel : HttpMessageHandler
{
    int _attempts;

    internal int Attempts => Volatile.Read(ref _attempts);

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _attempts);
        var response = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Version = HttpVersion.Version20,
            RequestMessage = request,
            Content = new ByteArrayContent([])
        };
        response.Content.Headers.ContentType = new MediaTypeHeaderValue("application/grpc");
        response.Headers.Add("grpc-status", "14");
        response.Headers.Add("grpc-message", "unavailable");

        // Keep the keyed retry test independent of the backoff delay.
        response.Headers.Add("grpc-retry-pushback-ms", "0");
        return Task.FromResult(response);
    }
}
