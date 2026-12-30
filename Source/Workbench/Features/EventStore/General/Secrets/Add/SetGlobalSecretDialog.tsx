// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { SetGlobalSecret } from 'Features/Secrets';
import strings from 'Strings';
import { CommandDialog } from '@cratis/components/CommandDialog';
import { InputTextField } from '@cratis/components/CommandForm';
import { DialogResult, useDialogContext } from '@cratis/arc.react/dialogs';

/**
 * Sets a global secret, which every event store of the kernel sees unless it has a narrower one of the same name. Only an administrator can.
 * The value is entered in a password field and is never shown again.
 */
export const SetGlobalSecretDialog = () => {
    const { closeDialog } = useDialogContext<object>();

    return (
        <CommandDialog
            command={SetGlobalSecret}
            title={strings.eventStore.general.secrets.dialogs.setGlobalSecret.title}
            okLabel={strings.general.buttons.ok}
            cancelLabel={strings.general.buttons.cancel}
            width="600px"
            onConfirm={() => closeDialog(DialogResult.Ok)}
            onCancel={() => closeDialog(DialogResult.Cancelled)}>
            <div className="p-fluid">
                <InputTextField<SetGlobalSecret>
                    value={c => c.name}
                    title={strings.eventStore.general.secrets.dialogs.setGlobalSecret.name}
                />
                <InputTextField<SetGlobalSecret>
                    value={c => c.value}
                    title={strings.eventStore.general.secrets.dialogs.setGlobalSecret.value}
                    type="password"
                />
            </div>
        </CommandDialog>
    );
};
