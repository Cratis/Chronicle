// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using ClaimSpecs = Cratis.Chronicle.Storage.Sinks.for_ISink.when_applying_changes_with_a_claim;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.for_InMemorySink.when_applying_changes_with_a_claim;

/// <summary>
/// Main and parent writes from one delivery must be independent.
/// </summary>
public class and_the_event_also_writes_the_parent : ClaimSpecs.and_the_event_also_writes_the_parent<InMemorySinkHarness>;
