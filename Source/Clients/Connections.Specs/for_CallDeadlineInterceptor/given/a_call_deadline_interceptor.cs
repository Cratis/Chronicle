// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Grpc.Core;
using Grpc.Core.Interceptors;

namespace Cratis.Chronicle.Connections.for_CallDeadlineInterceptor.given;

public class a_call_deadline_interceptor : Specification
{
    protected readonly ManualTimeProvider _time = new();
    internal CallDeadlineInterceptor _interceptor;
    protected CallOptions _transportOptions;

    protected static ClientInterceptorContext<string, string> Context(
        CallOptions options = default,
        MethodType type = MethodType.Unary,
        string service = "Cratis.Chronicle.Contracts.Sequences.EventSequences",
        string method = "Append") =>
        new(new Method<string, string>(type, service, method, Marshallers.StringMarshaller, Marshallers.StringMarshaller), "localhost", options);

    protected static AsyncUnaryCall<string> Response(Task<string> response) =>
        new(response, Task.FromResult(new Metadata()), () => Status.DefaultSuccess, () => new Metadata(), () => { });

    protected AsyncUnaryCall<string> StartCall(string request, ClientInterceptorContext<string, string> context)
    {
        _transportOptions = context.Options;
        return Response(Task.FromResult(request));
    }

    void Establish() => _interceptor = new(CallDeadlineInterceptor.DefaultDeadline, _time);
}
