// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Events.Constraints;
using Orleans.Core;

namespace Cratis.Chronicle.Events.Constraints.for_ConstraintReindexReconciler.given;

/// <summary>
/// Stores the definitions one at a time, as the grain storage provider of the constraints does.
/// </summary>
/// <param name="definitions">The <see cref="IConstraintsStorage"/> the definitions are in.</param>
/// <param name="canSave">Gets whether another definition can be stored, given how many this write has stored.</param>
/// <param name="canRead">Gets whether the definitions can be read.</param>
public class ConstraintsStateStorage(IConstraintsStorage definitions, Func<int, bool> canSave, Func<bool> canRead) : IStorage<ConstraintsState>
{
    public string Etag => string.Empty;
    public bool RecordExists => true;
    public ConstraintsState State { get; set; } = new();

    public async Task ReadStateAsync()
    {
        if (!canRead())
        {
            throw new TimeoutException("The definitions cannot be read");
        }

        State = new() { Constraints = [.. await definitions.GetDefinitions()] };
    }

    public async Task WriteStateAsync()
    {
        var saved = 0;
        foreach (var definition in State.Constraints.ToArray())
        {
            if (!canSave(saved))
            {
                throw new InvalidOperationException("The definition cannot be stored");
            }

            await definitions.SaveDefinition(definition);
            saved++;
        }
    }

    public Task ClearStateAsync() => Task.CompletedTask;
}
