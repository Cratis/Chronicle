// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Storage.Observation;

/// <summary>Storage could not determine whether an observer snapshot save committed.</summary>
/// <param name="observerId">The observer whose state was being saved.</param>
/// <param name="inner">The original write error.</param>
public class ObserverStateSaveOutcomeUnknown(ObserverId observerId, Exception inner)
    : Exception($"Could not determine whether the state save for observer '{observerId}' committed", inner);
