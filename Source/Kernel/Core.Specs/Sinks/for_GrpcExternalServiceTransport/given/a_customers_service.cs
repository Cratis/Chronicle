// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.ExternalServices;
using Cratis.Chronicle.ExternalServices;

namespace Cratis.Chronicle.Sinks.for_GrpcExternalServiceTransport.given;

/// <summary>
/// A gRPC server of 'customers.Customers', described by a descriptor set, that records what it is called with.
/// </summary>
public class a_customers_service : Specification
{
    protected readonly EventStoreName _eventStore = "crm";
    protected readonly List<string> _paths = [];
    protected readonly List<byte[]> _messages = [];
    protected readonly List<HttpRequestMessage> _requests = [];
    protected GrpcExternalServiceTransport _transport;
    protected ExternalServiceCall _call = new("crm", "idem-1", "corr-1");

    /// <summary>Gets or sets the gRPC status the server answers with.</summary>
    protected string _status = "0";

    /// <summary>Gets or sets the message the server answers with.</summary>
    protected byte[] _response = [];

    void Establish()
    {
        var factory = Substitute.For<IExternalServiceHttpClientFactory>();
        factory.Create(Arg.Any<ExternalServiceDefinition>()).Returns(_ => Task.FromResult(new HttpClient(new customers_handler(this)) { BaseAddress = new Uri("http://customers:50051/") }));
        var service = new ExternalServiceDefinition(
            "customers",
            "CustomersApi",
            new(
                ExternalServiceEndpointType.Grpc,
                new("http://customers:50051", ExternalServiceAuthorization.None, new Dictionary<string, string>()),
                Schema: new(GrpcSchemaSource.Descriptor, CustomersDescriptorSet.Create()),
                Writes: new(
                    true,
                    new Dictionary<string, ExternalServiceOperation>
                    {
                        ["Put"] = new(ExternalServiceOperationRole.Upsert, "customers.Customers/Put"),
                        ["PutWrapped"] = new(ExternalServiceOperationRole.Upsert, "customers.Customers/PutWrapped", KeyField: "id", BodyField: "customer"),
                        ["Get"] = new(ExternalServiceOperationRole.Read, "customers.Customers/Get", KeyField: "id"),
                        ["GetWrapped"] = new(ExternalServiceOperationRole.Read, "customers.Customers/GetWrapped", KeyField: "id", BodyField: "customer"),
                        ["Delete"] = new(ExternalServiceOperationRole.Remove, "customers.Customers/Delete", KeyField: "id")
                    })));
        _transport = new(service, factory);
    }

    sealed class customers_handler(a_customers_service owner) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            owner._paths.Add(request.RequestUri!.AbsolutePath);
            owner._requests.Add(request);
            var body = await request.Content!.ReadAsByteArrayAsync(cancellationToken);
            owner._messages.Add(body[5..]);

            var message = owner._response;
            var frame = new byte[5 + message.Length];
            frame[1] = (byte)(message.Length >> 24);
            frame[2] = (byte)(message.Length >> 16);
            frame[3] = (byte)(message.Length >> 8);
            frame[4] = (byte)message.Length;
            message.CopyTo(frame, 5);

            var content = new ByteArrayContent(frame);
            content.Headers.ContentType = new("application/grpc");
            var response = new HttpResponseMessage(HttpStatusCode.OK) { Version = HttpVersion.Version20, Content = content };
            response.TrailingHeaders.Add("grpc-status", owner._status);
            return response;
        }
    }
}
