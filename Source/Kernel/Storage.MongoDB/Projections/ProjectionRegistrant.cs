// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;

namespace Cratis.Chronicle.Storage.MongoDB.Projections;

/// <summary>
/// Represents the recorded registrant of a projection: the application that last registered it.
/// </summary>
/// <param name="Id">The unique identifier of the projection.</param>
/// <param name="Registrant">The registrant.</param>
public record ProjectionRegistrant(ProjectionId Id, string Registrant);
