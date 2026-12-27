// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using ClaimSpecs = Cratis.Chronicle.Storage.Sinks.for_ISink.when_applying_changes_with_a_claim;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.for_InMemorySink.when_applying_changes_with_a_claim;

/// <summary>
/// A join-only event cannot claim a keyed write it did not make.
/// </summary>
public class and_the_changes_only_join_other_rows : ClaimSpecs.and_the_changes_only_join_other_rows<InMemorySinkHarness>;
