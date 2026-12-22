// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;

namespace Cratis.Chronicle.Integration.Projections.Scenarios.when_projecting_from_all_with_unmatched_joins;

[EventType]
public record ThingStarted(Guid LinkId);
