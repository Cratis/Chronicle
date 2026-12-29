// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage.MongoDB.Generations.Fencing;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks;

/// <summary>
/// Holds everything that depends on how a read model container stores times of day, so one operation uses one format throughout.
/// </summary>
/// <param name="converter">The converter for keys and values.</param>
/// <param name="expandoObjectConverter">The converter between documents and objects.</param>
/// <param name="changesetConverter">The converter for changesets.</param>
/// <param name="writes">The <see cref="ISinkWrites"/> executing the data writes.</param>
internal sealed class SinkTimeMode(
    IMongoDBConverter converter,
    IExpandoObjectConverter expandoObjectConverter,
    IChangesetConverter changesetConverter,
    ISinkWrites writes)
{
    /// <summary>
    /// Gets the format times of day are stored in.
    /// </summary>
    internal TimeOfDayFormat Format => Converter.TimeOfDayFormat;

    /// <summary>
    /// Gets the converter for keys and values.
    /// </summary>
    internal IMongoDBConverter Converter { get; } = converter;

    /// <summary>
    /// Gets the converter between documents and objects.
    /// </summary>
    internal IExpandoObjectConverter ExpandoObjectConverter { get; } = expandoObjectConverter;

    /// <summary>
    /// Gets the converter for changesets.
    /// </summary>
    internal IChangesetConverter ChangesetConverter { get; } = changesetConverter;

    /// <summary>
    /// Gets the <see cref="ISinkWrites"/> executing the data writes.
    /// </summary>
    internal ISinkWrites Writes { get; } = writes;

    /// <summary>
    /// Prepares the options of an update made without <see cref="Writes"/>, such as one in a transaction.
    /// </summary>
    /// <param name="options">The options to prepare.</param>
    /// <returns>The same options; for text times they hint the container index and bypass the validator.</returns>
    internal UpdateOptions Apply(UpdateOptions options)
    {
        if (Format == TimeOfDayFormat.Text)
        {
            options.Hint = TextTimeContainer.IndexName;
            options.BypassDocumentValidation = true;
        }

        return options;
    }
}
