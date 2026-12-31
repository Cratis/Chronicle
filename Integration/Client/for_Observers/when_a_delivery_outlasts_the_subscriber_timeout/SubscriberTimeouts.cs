// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Integration.for_Observers.when_a_delivery_outlasts_the_subscriber_timeout;

/// <summary>
/// The short subscriber timeouts these specifications give their observers, one event store per specification.
/// </summary>
/// <remarks>
/// The kernel reads a timeout per observer by its exact key, so no other specification on the shared kernel is affected.
/// </remarks>
public static class SubscriberTimeouts
{
    public const string StoppingReactorStore = "stopping-client-with-a-reactor";
    public const string StoppingReducerStore = "stopping-client-with-a-reducer";
    public const string RunningReactorStore = "running-client-with-a-reactor";
    public const string RunningReducerStore = "running-client-with-a-reducer";

    /// <summary>
    /// The subscriber timeout: shorter than the five seconds a stopping client gives its handlers when no delivery has a deadline.
    /// </summary>
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(4);

    /// <summary>
    /// Gets the kernel configuration, as environment variables.
    /// </summary>
    public static IReadOnlyDictionary<string, string> KernelEnvironment => new Dictionary<string, string>
    {
        [VariableFor(WorkReactor.Id, StoppingReactorStore)] = Seconds,
        [VariableFor(WorkReducer.Id, StoppingReducerStore)] = Seconds,
        [VariableFor(WorkReactor.Id, RunningReactorStore)] = Seconds,
        [VariableFor(WorkReducer.Id, RunningReducerStore)] = Seconds
    };

    static string Seconds => ((int)Timeout.TotalSeconds).ToString(System.Globalization.CultureInfo.InvariantCulture);

    static string VariableFor(string observerId, string eventStore) =>
        $"Cratis__Chronicle__ObserverSubscriberTimeouts__{observerId}#{eventStore}#Default#event-log";
}
