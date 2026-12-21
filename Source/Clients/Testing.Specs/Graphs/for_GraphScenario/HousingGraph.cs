// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;
using Cratis.Chronicle.Keys;
using Cratis.Chronicle.Projections.Graphs;
using Cratis.Chronicle.Projections.ModelBound;

#pragma warning disable SA1649 // File name should match first type name
#pragma warning disable SA1402 // File may only contain a single type
namespace Cratis.Chronicle.Testing.Graphs.for_GraphScenario.Housing;

[EventType]
public record HousingResidentRegistered(Guid ResidentId, string Name);

[EventType]
public record HousingNeighboursMet(Guid ResidentId, Guid NeighbourId);

[Graph("Housing")]
[Node]
[FromEvent<HousingResidentRegistered>]
public record Resident([Key] Guid ResidentId, string Name);

[Graph("Housing")]
[Edge("NEIGHBOUR_OF")]
[EdgeFrom<HousingNeighboursMet>(sourceKey: nameof(HousingNeighboursMet.ResidentId), targetKey: nameof(HousingNeighboursMet.NeighbourId))]
public record NeighbourOf([Source<Resident>] Guid ResidentId, [Target<Resident>] Guid NeighbourId, string Street);
