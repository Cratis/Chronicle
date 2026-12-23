// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.ExternalServices;
using Cratis.Chronicle.ExternalServices;

namespace Cratis.Chronicle.Captures.Engine.for_GrpcCaptureSourceReader.given;

/// <summary>
/// A gRPC server that answers 'spectrum.Resolver/FindVessels' and nothing else: it has no reflection service, so a call to it is a 404.
/// </summary>
public class a_spectrum_that_has_no_reflection : Specification
{
    protected readonly EventStoreName _eventStore = "prism";
    protected readonly List<string> _paths = [];
    protected GrpcCaptureSourceReader _reader;

    void Establish()
    {
        var factory = Substitute.For<IExternalServiceHttpClientFactory>();

        // The reader owns the client it is given and disposes it, so every call gets its own.
        factory.Create(Arg.Any<ExternalServiceDefinition>()).Returns(_ => Task.FromResult(new HttpClient(new spectrum_handler(_paths)) { BaseAddress = new Uri("http://spectrum:50051/") }));
        _reader = new(factory);
    }

    protected static ExternalServiceDefinition Spectrum(GrpcSchema? schema) => new(
        "spectrum",
        "Spectrum",
        new ExternalServiceEndpoint(
            ExternalServiceEndpointType.Grpc,
            new HttpEndpointConfiguration("http://spectrum:50051", ExternalServiceAuthorization.None, new Dictionary<string, string>()),
            Schema: schema));

    sealed class spectrum_handler(List<string> paths) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            paths.Add(request.RequestUri!.AbsolutePath);
            if (request.RequestUri.AbsolutePath != "/spectrum.Resolver/FindVessels")
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound) { Version = HttpVersion.Version20 });
            }

            var message = GrpcDescriptorSets.VesselsResponse("9074729", "Ocean Voyager");
            var frame = new byte[5 + message.Length];
            frame[1] = (byte)(message.Length >> 24);
            frame[2] = (byte)(message.Length >> 16);
            frame[3] = (byte)(message.Length >> 8);
            frame[4] = (byte)message.Length;
            message.CopyTo(frame, 5);

            var content = new ByteArrayContent(frame);
            content.Headers.ContentType = new("application/grpc");
            var response = new HttpResponseMessage(HttpStatusCode.OK) { Version = HttpVersion.Version20, Content = content };
            response.TrailingHeaders.Add("grpc-status", "0");
            return Task.FromResult(response);
        }
    }
}
