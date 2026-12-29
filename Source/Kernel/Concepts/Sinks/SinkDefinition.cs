// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Sinks;

/// <summary>
/// Represents the definition of where to store results from a projection.
/// </summary>
/// <param name="Configuration">Unique <see cref="SinkConfigurationId"/> for the configuration.</param>
/// <param name="Type">Type of store.</param>
/// <param name="EventSequence">Event-sequence target metadata; required exactly when <paramref name="Type"/> is the event-sequence sink.</param>
/// <param name="ExternalService">External-service target metadata; required exactly when <paramref name="Type"/> is the external-service sink.</param>
[GenerateSerializer]
[Alias("Cratis.Chronicle.Concepts.Sinks.SinkDefinition")]
public record SinkDefinition([Id(0)] SinkConfigurationId Configuration, [Id(1)] SinkTypeId Type, [Id(2)] EventSequenceSinkConfiguration? EventSequence = null, [Id(4)] ExternalServiceSinkConfiguration? ExternalService = null)
{
    /// <summary>
    /// Gets the none representation of <see cref="SinkDefinition"/>.
    /// </summary>
    public static readonly SinkDefinition None = new(SinkConfigurationId.None, SinkTypeId.None);

    [Id(3)]
    readonly SinkName _name = SinkName.Default;

    /// <summary>
    /// Gets the name of the sink configuration to store to. <see cref="SinkName.Default"/> means the default sink for the kind of read model.
    /// </summary>
    /// <remarks>
    /// Definitions stored before named sinks existed have no name; they read as <see cref="SinkName.Default"/>.
    /// </remarks>
    public SinkName Name
    {
        get => _name ?? SinkName.Default;
        init => _name = value ?? SinkName.Default;
    }

    /// <summary>
    /// Refuses a sink definition whose type and event-target metadata disagree, so that metadata can never be
    /// ignored by a read-model sink and a missing target can never fall back to a read model or the event log.
    /// </summary>
    /// <exception cref="InconsistentEventSequenceSink">Thrown when the type and the event-target metadata disagree.</exception>
    /// <exception cref="InconsistentExternalServiceSink">Thrown when the type and the external-service metadata disagree.</exception>
    public void EnsureReadModelSupported()
    {
        if ((EventSequence is null) == (Type == WellKnownSinkTypes.EventSequence))
        {
            throw new InconsistentEventSequenceSink();
        }

        if ((ExternalService is null) == (Type == WellKnownSinkTypes.ExternalService))
        {
            throw new InconsistentExternalServiceSink();
        }

        EventSequence?.EnsureDestinationAllowed();
    }
}
