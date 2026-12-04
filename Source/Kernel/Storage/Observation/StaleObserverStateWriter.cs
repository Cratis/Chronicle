// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Storage.Observation;

/// <summary>
/// The exception that is thrown when an observer activation writes its checkpoint after a newer activation has claimed it.
/// </summary>
/// <param name="observerId">The observer whose checkpoint write was refused.</param>
/// <param name="owner">The event sequence addressed by the writing activation.</param>
public class StaleObserverStateWriter(ObserverId observerId, EventSequenceId owner)
    : Exception($"A newer activation owns the checkpoint of observer '{observerId}' on event sequence '{owner}'; this activation's write was refused");
