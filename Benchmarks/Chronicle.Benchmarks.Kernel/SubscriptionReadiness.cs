// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Benchmarks.Kernel;

/// <summary>
/// How many observers of a group have an established subscription, and how many are only assigned one.
/// </summary>
/// <param name="Established">Observers whose subscription has finished setting up and can receive events.</param>
/// <param name="Assigned">Observers that have a subscription assigned, including those still setting up.</param>
internal sealed record SubscriptionReadiness(int Established, int Assigned);
