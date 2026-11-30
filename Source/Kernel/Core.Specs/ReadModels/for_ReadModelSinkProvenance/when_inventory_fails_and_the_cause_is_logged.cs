// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Grpc.Core;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.ReadModels.for_ReadModelSinkProvenance;

public class when_inventory_fails_and_the_cause_is_logged : given.a_provenance_inventory
{
    readonly InvalidOperationException _failure = new("the real cause");
    ILogger<ReadModelSinkProvenance> _logger = null!;
    ReadModelSinkProvenance _logging = null!;
    Exception? _error;

    void Establish()
    {
        _logger = Substitute.For<ILogger<ReadModelSinkProvenance>>();
        _logger.IsEnabled(Arg.Any<LogLevel>()).Returns(true);
        _logging = new ReadModelSinkProvenance(_storage, _logger);
        _eventStore.ReadModels.GetAll().Returns(_ => Task.FromException<IEnumerable<ReadModelDefinition>>(_failure));
    }

    async Task Because() => _error = await Catch.Exception(() => _logging.Preserve(Store));

    [Fact] void should_still_refuse_the_caller() => ((RpcException)_error!).StatusCode.ShouldEqual(StatusCode.PermissionDenied);

    [Fact] void should_log_the_underlying_exception() =>
        _logger.ReceivedCalls().Any(call => call.GetMethodInfo().Name == nameof(ILogger.Log) && call.GetArguments()[3] is Exception exception && ReferenceEquals(exception, _failure)).ShouldBeTrue();
}
