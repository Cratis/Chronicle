// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.ReadModels.for_ReadModelsCompliance.given;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Observation.Reducers.Clients.for_ReducerObserverSubscriber.when_the_key_store_cannot_answer.given;

/// <summary>
/// Makes the protected state, and the key store it is read through, available to specs that already have another context.
/// </summary>
public class ProtectedReadModelState : protected_state_and_a_key_store_that_can_fail
{
    public const string Partition = Subject;

    public JsonSchema Schema => _schema;

    public IReadModelsCompliance Compliance => _compliance;

    public ExpandoObject Stored => _state;

    public static ExpandoObject Values(string email, string apiKey, string license) => Plain(email, apiKey, license);

    public string AsJson(ExpandoObject state) => Json(state);

    public async Task<string> ReleasedAsJson(ExpandoObject state) => Json(await _compliance.Release("store", "Default", _schema, state));

    public void FailAtTheFence() => _fenceFailure = new IOException("unreachable");

    public void FailReadingKeys() => _keyReadFailure = new IOException("unreachable");

    public void Recover()
    {
        _fenceFailure = null;
        _keyReadFailure = null;
    }
}
