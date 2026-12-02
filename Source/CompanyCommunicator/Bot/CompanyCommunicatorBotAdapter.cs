// <copyright file="CompanyCommunicatorBotAdapter.cs" company="Microsoft">
// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.
// </copyright>

namespace Microsoft.Teams.Apps.CompanyCommunicator.Bot
{
    using System;
    using System.Threading.Tasks;
    using Microsoft.Bot.Builder.Integration.AspNet.Core;
    using Microsoft.Bot.Connector.Authentication;
    using Microsoft.Extensions.Options;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Secrets;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Services.CommonBot;

    /// <summary>
    /// The Company Communicator Bot Adapter.
    /// </summary>
    public class CompanyCommunicatorBotAdapter : BotFrameworkHttpAdapter
    {
        private readonly ICertificateProvider certificateProvider;
        private readonly string tenantId;

        /// <summary>
        /// Initializes a new instance of the <see cref="CompanyCommunicatorBotAdapter"/> class.
        /// </summary>
        /// <param name="credentialProvider">Credential provider service instance.</param>
        /// <param name="companyCommunicatorBotFilterMiddleware">Teams message filter middleware instance.</param>
        /// <param name="certificateProvider">Certificate provider service instance.</param>
        /// <param name="botOptions">The bot options, used to supply the explicit Azure AD tenant
        /// (channelAuthTenant) that this bot's SingleTenant Azure Bot resources require for token
        /// acquisition; see remarks on BuildCredentialsAsync below.</param>
        public CompanyCommunicatorBotAdapter(
            ICredentialProvider credentialProvider,
            CompanyCommunicatorBotFilterMiddleware companyCommunicatorBotFilterMiddleware,
            ICertificateProvider certificateProvider,
            IOptions<BotOptions> botOptions)
            : base(credentialProvider)
        {
            companyCommunicatorBotFilterMiddleware = companyCommunicatorBotFilterMiddleware ?? throw new ArgumentNullException(nameof(companyCommunicatorBotFilterMiddleware));
            this.certificateProvider = certificateProvider ?? throw new ArgumentNullException(nameof(certificateProvider));
            this.tenantId = botOptions?.Value?.TenantId ?? throw new ArgumentNullException(nameof(botOptions));

            // Middleware
            this.Use(companyCommunicatorBotFilterMiddleware);
        }

        /// <inheritdoc/>
        /// <remarks>
        /// Same AADSTS700016 fix already applied to
        /// <c>CompanyCommunicator.Common.Adapter.CCBotFrameworkHttpAdapter</c>: the base
        /// <see cref="BotFrameworkAdapter.BuildCredentialsAsync"/> implementation constructs
        /// <see cref="MicrosoftAppCredentials"/> using only (appId, password) - without an explicit
        /// channelAuthTenant. This bot's Azure Bot resources are configured as msaAppType=SingleTenant,
        /// so MSAL token acquisition must be given the explicit tenant; otherwise it resolves to an
        /// unrelated tenant and fails with AADSTS700016 ("Application ... was not found in the
        /// directory ..."). This adapter is used specifically by the "Preview in this channel"
        /// feature (DraftNotificationPreviewService -> ContinueConversationAsync), which is why the
        /// bug only reproduced there and not on the main send path (already fixed via
        /// CCBotFrameworkHttpAdapter). This override replicates the base secret-based credential
        /// construction but passes this.tenantId as the channelAuthTenant parameter.
        /// </remarks>
        protected override async Task<AppCredentials> BuildCredentialsAsync(string appId, string oAuthScope = null)
        {
            appId = appId ?? throw new ArgumentNullException(nameof(appId));

            if (!this.certificateProvider.IsCertificateAuthenticationEnabled())
            {
                var appPassword = await this.CredentialProvider.GetAppPasswordAsync(appId);
                return new MicrosoftAppCredentials(appId, appPassword, this.tenantId, this.HttpClient, this.Logger, oAuthScope);
            }

            var cert = await this.certificateProvider.GetCertificateAsync(appId);
            var options = new CertificateAppCredentialsOptions()
            {
                AppId = appId,
                ClientCertificate = cert,
                OauthScope = oAuthScope,
            };

            var certificateAppCredentials = new CertificateAppCredentials(options) as AppCredentials;
            return certificateAppCredentials;
        }
    }
}
