// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;
using Cratis.Chronicle.Keys;
using Cratis.Chronicle.Projections.Graphs;
using Cratis.Chronicle.Projections.ModelBound;

#pragma warning disable SA1649 // File name should match first type name
#pragma warning disable SA1402 // File may only contain a single type
namespace Cratis.Chronicle.Testing.Graphs.for_GraphScenario.Census;

[EventType]
public record CensusResidentRegistered(Guid ResidentId, string Name);

[EventType]
public record CensusNeighboursMet(Guid ResidentId, Guid NeighbourId);

[Graph("Census")]
[Node]
[FromEvent<CensusResidentRegistered>]
public record Resident([Key] Guid ResidentId, string Name);

[Graph("Census")]
[Edge("NEIGHBOUR_OF")]
[EdgeFrom<CensusNeighboursMet>(sourceKey: nameof(CensusNeighboursMet.ResidentId), targetKey: nameof(CensusNeighboursMet.NeighbourId))]
public record NeighbourOf([Source<Resident>] Guid ResidentId, [Target<Resident>] Guid NeighbourId, string Street);
