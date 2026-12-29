// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Sinks;
using Orleans.Serialization.Invocation;

namespace Cratis.Chronicle.Setup.Serialization.for_KernelSerializers;

public class when_round_tripping_an_external_service_sink_refusal : given.the_kernel_serializers
{
    [Fact]
    public void should_preserve_the_type_and_message_in_the_grain_response()
    {
        var refusal = new ExternalServiceSinkRefused("customers", "there is no external service named 'CustomersApi'.");
        using var sent = Response.FromException(refusal);
        using var received = (Response)SendBetweenSilos(typeof(Response), sent)!;

        var exception = received.Exception;

        exception.ShouldBeOfExactType<ExternalServiceSinkRefused>();
        exception!.Message.ShouldEqual(refusal.Message);
    }
}
