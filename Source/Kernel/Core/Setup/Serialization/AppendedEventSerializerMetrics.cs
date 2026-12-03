// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Diagnostics;
using Cratis.Metrics;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Chronicle.Setup.Serialization;

/// <summary>
/// Reports the number of parsed schemas retained by the Orleans appended event codec.
/// </summary>
internal sealed class AppendedEventSerializerMetrics
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AppendedEventSerializerMetrics"/> class.
    /// </summary>
    /// <param name="codec">The serializer instance registered as the Orleans codec.</param>
    /// <param name="meter">The Chronicle meter, if registered by the host.</param>
    public AppendedEventSerializerMetrics(
        AppendedEventSerializer codec,
        [FromKeyedServices(WellKnown.MeterName)] IMeter<AppendedEventSerializerMetrics>? meter = null)
    {
        meter?.ActualMeter?.CreateObservableGauge(
            WellKnownMetricNames.SerializationAppendedEventSchemas,
            () => codec.CachedSchemaCount,
            WellKnownMetricNames.SerializationAppendedEventSchemasUnit,
            "Number of distinct schema texts cached by the appended event codec on this silo");
    }
}
