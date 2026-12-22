// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Projections;

namespace Cratis.Chronicle.Storage.Sinks;

/// <summary>
/// Identifies the projection and sequence that own a root-join sink position.
/// </summary>
/// <param name="ProjectionId">The projection writing into the sink.</param>
/// <param name="EventSequenceId">The sequence supplying events to the projection.</param>
public sealed record ProjectionSinkWriter(ProjectionId ProjectionId, EventSequenceId EventSequenceId);
