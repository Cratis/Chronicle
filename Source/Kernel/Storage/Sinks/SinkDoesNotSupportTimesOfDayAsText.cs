// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;

namespace Cratis.Chronicle.Storage.Sinks;

/// <summary>
/// The exception thrown when a sink cannot keep a read model's times of day as text.
/// </summary>
/// <param name="readModel">The read model that requested the format.</param>
/// <param name="sinkType">The type of the sink that does not support the format.</param>
public class SinkDoesNotSupportTimesOfDayAsText(ReadModelIdentifier readModel, SinkTypeId sinkType)
    : CannotKeepTimesOfDayAsText($"Read model '{readModel}' keeps times of day as text, which the '{sinkType}' sink does not support. Remove [TimesOfDayAsText], or store the read model in a sink that supports it.")
{
    /// <summary>
    /// Gets the read model that requested the format.
    /// </summary>
    public ReadModelIdentifier ReadModel { get; } = readModel;

    /// <summary>
    /// Gets the type of the sink that does not support the format.
    /// </summary>
    public SinkTypeId SinkType { get; } = sinkType;
}
