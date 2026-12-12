// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Namespaces;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Namespaces.for_NamespaceRemovalRecovery.given;

public class a_failing_cleanup_effect : a_removal
{
    protected const string SensitiveDetail = "sensitive-provider-detail";
    protected readonly Exception _failure = new InvalidOperationException("observer removal failed", new TimeoutException(SensitiveDetail));
    protected readonly ILogger _logger = Substitute.For<ILogger>();

    void Establish()
    {
        _logger.IsEnabled(LogLevel.Warning).Returns(true);
        _execute = state => state.Stage == NamespaceRemovalStage.Cleanup ? Task.FromException(_failure) : Task.CompletedTask;
        _recovery = new(
            _storage,
            async state =>
            {
                await _execute(state);
                return NamespaceRemovalStageOutcome.Completed;
            },
            _clock,
            eventStore: _store,
            abandonedEffects: _abandonedEffects,
            logger: _logger);
    }
}
