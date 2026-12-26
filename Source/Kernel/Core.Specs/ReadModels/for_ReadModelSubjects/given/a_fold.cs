// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage;

namespace Cratis.Chronicle.ReadModels.for_ReadModelSubjects.given;

public class a_fold : Specification
{
    ExpandoObject _state;

    protected Dictionary<string, string> subjects => ReadModelSubjects.From(
        ((IDictionary<string, object?>)_state)[WellKnownProperties.Subjects]);

    protected void Contribute(PropertyPath path, Subject subject, bool pathKeys = false)
    {
        var @event = new AppendedEvent(EventContext.Empty with { Subject = subject }, new ExpandoObject());
        var change = new PropertiesChanged<ExpandoObject>(_state, [new PropertyDifference(path, null, "changed")]);
        ReadModelSubjects.TrackChanges(_state, [change], @event, pathKeys);
    }

    void Establish()
    {
        _state = new ExpandoObject();
        ((IDictionary<string, object?>)_state)[WellKnownProperties.Subject] = "first-subject";
    }
}
