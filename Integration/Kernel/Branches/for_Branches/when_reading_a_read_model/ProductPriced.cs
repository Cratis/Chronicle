// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;

namespace Cratis.Chronicle.Kernel.Integration.Branches.for_Branches.when_reading_a_read_model;

/// <summary>
/// The event the read model is projected from. It is used by no other specification, so the projection it feeds never
/// observes the events other specifications append.
/// </summary>
/// <param name="Price">The new price.</param>
[EventType]
public record ProductPriced(decimal Price);
