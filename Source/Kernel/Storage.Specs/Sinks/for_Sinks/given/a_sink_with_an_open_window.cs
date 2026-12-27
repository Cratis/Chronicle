// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.Storage.Sinks.for_Sinks.given;

public class a_sink_with_an_open_window : a_sink_factory
{
    protected ReadModelDefinition _changed;
    protected ISink _replacement;
    protected bool _windowOpen;
    protected int _replacementsCreated;
    protected int _replacementsInitialized;

    void Establish()
    {
        _changed = _model with { Indexes = [new IndexDefinition("added")] };
        _windowOpen = true;
        _sink.IsInBulkMode.Returns(_ => _windowOpen);
        _sink.HasOpenWindow.Returns(_ => _windowOpen);
        _sink.LeaveReplay().Returns(_ =>
        {
            _windowOpen = false;
            return Task.CompletedTask;
        });

        _replacement = Substitute.For<ISink>();
        _replacement.EnsureIndexes().Returns(_ =>
        {
            _replacementsInitialized++;
            return Task.CompletedTask;
        });
        _factory.CreateFor(string.Empty, string.Empty, _changed).Returns(_ =>
        {
            _replacementsCreated++;
            return _replacement;
        });
    }
}
