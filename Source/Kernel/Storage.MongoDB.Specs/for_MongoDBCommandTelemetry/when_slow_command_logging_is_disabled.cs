// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.for_MongoDBCommandTelemetry.given;

namespace Cratis.Chronicle.Storage.MongoDB.for_MongoDBCommandTelemetry;

public class when_slow_command_logging_is_disabled : command_events
{
    void Establish() => ConfigureTelemetry(TimeSpan.Zero);

    void Because() => Succeed(Start(), DefaultThreshold);

    [Fact] void should_not_create_a_timer() => Time.TimersCreated.ShouldEqual(0);
    [Fact] void should_not_warn() => Logger.Warnings.ShouldBeEmpty();
}
