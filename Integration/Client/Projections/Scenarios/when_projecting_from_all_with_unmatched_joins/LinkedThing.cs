// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Integration.Projections.Scenarios.when_projecting_from_all_with_unmatched_joins;

public record LinkedThing(Guid Id, Guid LinkId, int EventCount);
