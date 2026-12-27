// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Clients;
using Cratis.Chronicle.Contracts.ReadModels;

namespace Cratis.Chronicle.ReadModels.for_ReadModels.when_registering;

public class with_times_of_day_as_text : given.a_read_model_with_times_of_day_as_text
{
    void Establish() => ConnectToKernelWith(KernelCapabilities.TimesOfDayAsText);

    async Task Because() => await _readModels.Register();

    [Fact] void should_ask_for_text() => _request.ReadModels.Single().TimesOfDay.ShouldEqual(TimeOfDayFormat.Text);
}
