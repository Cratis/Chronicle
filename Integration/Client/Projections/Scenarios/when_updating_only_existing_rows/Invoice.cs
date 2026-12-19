// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Integration.Projections.Scenarios.when_updating_only_existing_rows;

public record Invoice(string Name, int Amount, string LastSource, string? PaymentMethodId = null, string? PaymentMethodLabel = null);
