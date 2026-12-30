// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { SetSecret } from 'Features/Secrets';
import strings from 'Strings';
import { useParams } from 'react-router-dom';
import { type EventStoreAndNamespaceParams } from 'Shared';
import { CommandDialog } from '@cratis/components/CommandDialog';
import { InputTextField } from '@cratis/components/CommandForm';
import { DialogResult, useDialogContext } from '@cratis/arc.react/dialogs';

/**
 * Sets a secret for the event store, or for one namespace of it. A secret that has the name and scope is replaced.
 * The value is entered in a password field and is never shown again.
 */
export const SetSecretDialog = () => {
    const params = useParams<EventStoreAndNamespaceParams>();
    const { closeDialog } = useDialogContext<object>();

    return (
        <CommandDialog
            command={SetSecret}
            initialValues={{
                eventStore: params.eventStore!,
                namespace: ''
            }}
            title={strings.eventStore.general.secrets.dialogs.setSecret.title}
            okLabel={strings.general.buttons.ok}
            cancelLabel={strings.general.buttons.cancel}
            width="600px"
            onConfirm={() => closeDialog(DialogResult.Ok)}
            onCancel={() => closeDialog(DialogResult.Cancelled)}>
            <div className="p-fluid">
                <InputTextField<SetSecret>
                    value={c => c.name}
                    title={strings.eventStore.general.secrets.dialogs.setSecret.name}
                />
                <InputTextField<SetSecret>
                    value={c => c.namespace}
                    title={strings.eventStore.general.secrets.dialogs.setSecret.namespace}
                    required={false}
                />
                <InputTextField<SetSecret>
                    value={c => c.value}
                    title={strings.eventStore.general.secrets.dialogs.setSecret.value}
                    type="password"
                />
            </div>
        </CommandDialog>
    );
};
