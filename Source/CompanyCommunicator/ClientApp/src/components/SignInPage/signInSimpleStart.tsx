// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

import React, { useEffect } from "react";
import * as microsoftTeams from "@microsoft/teams-js";
import { getAuthenticationConsentMetadata } from '../../apis/messageListApi';

const SignInSimpleStart: React.FunctionComponent = () => {
    useEffect(() => {
        const run = async () => {
            await microsoftTeams.app.initialize();

            const context = await microsoftTeams.app.getContext();
            const windowLocationOriginDomain = window.location.origin.replace("https://", "");
            const login_hint = context.user?.loginHint ? context.user.loginHint : "";

            const result = await getAuthenticationConsentMetadata(windowLocationOriginDomain, login_hint);
            window.location.assign(result.data);
        };

        run();
    });

    return (
        <></>
    );
};

export default SignInSimpleStart;