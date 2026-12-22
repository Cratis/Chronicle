// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Grpc.Core;

namespace Cratis.Chronicle.Connections.for_ChronicleConnection.when_checking_compatibility;

public class and_the_check_is_being_repeated : Specification
{
    static readonly Method<string, string> _method = new(MethodType.Unary, "Cratis.Chronicle.Contracts.Clients.ConnectionService", "CheckCompatibility", Marshallers.StringMarshaller, Marshallers.StringMarshaller);

    CancellationTokenSource _repeat;
    CallOptions _options;
    bool _cancelledBeforeTheRepeatWas;

    void Establish() => _repeat = new();

    void Because()
    {
        var transport = Substitute.For<CallInvoker>();
        transport.AsyncUnaryCall(_method, Arg.Any<string>(), Arg.Any<CallOptions>(), Arg.Any<string>()).Returns(call =>
        {
            _options = call.Arg<CallOptions>();
            return new AsyncUnaryCall<string>(new TaskCompletionSource<string>().Task, Task.FromResult(new Metadata()), () => Status.DefaultSuccess, () => new Metadata(), () => { });
        });

        ChronicleConnection.BoundRepeatedCalls(transport, _repeat.Token).AsyncUnaryCall(_method, null, default, "request");
        _cancelledBeforeTheRepeatWas = _options.CancellationToken.IsCancellationRequested;
        _repeat.Cancel();
    }

    void Destroy() => _repeat.Dispose();

    [Fact] void should_give_the_call_a_deadline() => _options.Deadline.ShouldNotBeNull();
    [Fact] void should_not_cancel_the_call_while_repeating() => _cancelledBeforeTheRepeatWas.ShouldBeFalse();
    [Fact] void should_cancel_the_call_with_the_repeat() => _options.CancellationToken.IsCancellationRequested.ShouldBeTrue();
}
