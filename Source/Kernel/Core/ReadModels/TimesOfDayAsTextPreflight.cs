// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Namespaces;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.ReadModels;

/// <summary>
/// Checks that every read model that keeps its times of day as text is stored where that is possible.
/// </summary>
internal static class TimesOfDayAsTextPreflight
{
    /// <summary>
    /// Ensures that the sinks of all definitions can keep the times of day the way the definitions ask for.
    /// </summary>
    /// <param name="store">The event store storage.</param>
    /// <param name="definitions">The submitted definitions, with their resolved sinks.</param>
    /// <param name="namespaces">The namespace snapshot.</param>
    /// <returns>Awaitable task.</returns>
    /// <exception cref="ReadModelsCannotKeepTimesOfDayAsText">One or more read models cannot keep their times of day as text.</exception>
    internal static async Task Ensure(IEventStoreStorage store, IEnumerable<ReadModelDefinition> definitions, IEnumerable<NamespaceState> namespaces)
    {
        var asText = definitions.Where(_ => _.TimesOfDay == TimeOfDayFormat.Text && HasContainer(_)).ToArray();
        if (asText.Length == 0) return;

        // The read models of global projections are stored outside the namespaces.
        var names = namespaces.Select(_ => _.Name).Append(EventStoreNamespaceName.Default).Append(EventStoreNamespaceName.NotSet).Distinct().ToArray();

        // Together, so the read models of one server share its check instead of each waiting for a server that does not answer.
        var refusals = (await Task.WhenAll(asText.Select(definition => FirstRefusal(store, definition, names)))).OfType<CannotKeepTimesOfDayAsText>().ToArray();
        if (refusals.Length > 0)
        {
            throw new ReadModelsCannotKeepTimesOfDayAsText(refusals);
        }
    }

    /// <summary>
    /// Determines whether a read model that is already stored gets another format for its times of day.
    /// </summary>
    /// <param name="existing">The stored definition, if any.</param>
    /// <param name="incoming">The incoming definition.</param>
    /// <returns>Whether the documents written before have another format than the ones written from now on.</returns>
    internal static bool ChangesFormat(ReadModelDefinition? existing, ReadModelDefinition incoming) =>
        existing is not null && existing.TimesOfDay != incoming.TimesOfDay && HasContainer(incoming);

    // A passive read model has no container, and an event sequence keeps events.
    static bool HasContainer(ReadModelDefinition definition) => SinkConfigurationRules.CanBeNamed(definition.Sink.Type);

    static async Task<CannotKeepTimesOfDayAsText?> FirstRefusal(IEventStoreStorage store, ReadModelDefinition definition, EventStoreNamespaceName[] namespaces)
    {
        foreach (var @namespace in namespaces)
        {
            try
            {
                await store.GetNamespace(@namespace).Sinks.EnsureCanKeepTimesOfDayAsText(definition);
            }
            catch (CannotKeepTimesOfDayAsText refusal)
            {
                return refusal;
            }
        }

        return null;
    }
}
