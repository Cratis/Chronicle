// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Configuration;

namespace Cratis.Chronicle.Projections.for_ProjectionsManager.given;

public class a_projections_manager_with_claim_based_retirement : a_projections_manager_grain
{
    protected override ChronicleOptions CreateOptions() => new() { Registration = new() { ClaimBasedRetirement = true } };
}
