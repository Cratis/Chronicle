// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Diagnostics;
using Cratis.Chronicle.Registrations.Telemetry;
using Cratis.Chronicle.Storage.Sinks;
using Microsoft.Extensions.Logging;
using Orleans.TestKit;

namespace Cratis.Chronicle.ReadModels.for_ReadModelsManager.when_registering_times_of_day_as_text.given;

public class read_models_with_times_of_day : for_ReadModelsManager.given.a_read_models_manager
{
    protected readonly IRegistrationTelemetry _telemetry = Substitute.For<IRegistrationTelemetry>();
    private protected readonly StructuredWarningCapture<ReadModelsManager> _log = new();

    protected override ISinkConfigurations SinkConfigurations
    {
        get
        {
            _silo.AddService(_telemetry);
            _silo.AddService<ILogger<ReadModelsManager>>(_log);
            return base.SinkConfigurations;
        }
    }

    protected static ReadModelDefinition ReadModelIn(SinkTypeId sinkType, string identifier = "orders", TimeOfDayFormat timesOfDay = TimeOfDayFormat.Text) =>
        DefinitionFor(identifier, identifier) with
        {
            Sink = new(SinkConfigurationId.None, sinkType),
            TimesOfDay = timesOfDay
        };

    protected void RefuseAllIn(SinkTypeId sinkType) => _sinks
        .EnsureCanKeepTimesOfDayAsText(Arg.Is<ReadModelDefinition>(_ => _.Sink.Type == sinkType))
        .Returns(call => Task.FromException(new SinkDoesNotSupportTimesOfDayAsText(call.Arg<ReadModelDefinition>().Identifier, sinkType)));
}
