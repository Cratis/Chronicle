// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { SecretScope } from 'Features/Secrets';
import strings from 'Strings';

export const getSecretScopeString = (scope: SecretScope): string => {
    switch (scope) {
        case SecretScope.global:
            return strings.eventStore.general.secrets.scopes.global;
        case SecretScope.namespace:
            return strings.eventStore.general.secrets.scopes.namespace;
        default:
            return strings.eventStore.general.secrets.scopes.eventStore;
    }
};
