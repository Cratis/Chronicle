// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Kernel.Integration.Branches.for_Branches.when_observing_production_live;

/// <summary>
/// The read model a live rehearsal and production both build.
/// </summary>
/// <param name="Received">How many deliveries were received; counted, so an event applied twice shows.</param>
/// <param name="Note">The note on the stock.</param>
public record Stock(int Received, string? Note);
