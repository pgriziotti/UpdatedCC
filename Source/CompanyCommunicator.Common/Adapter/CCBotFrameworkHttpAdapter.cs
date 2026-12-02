// <copyright file="CCBotFrameworkHttpAdapter.cs" company="Microsoft">
// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.
// </copyright>

namespace Microsoft.Teams.Apps.CompanyCommunicator.Common.Adapter
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Microsoft.Bot.Builder;
    using Microsoft.Bot.Builder.Integration.AspNet.Core;
    using Microsoft.Bot.Connector.Authentication;
    using Microsoft.Bot.Schema;
    using Microsoft.Extensions.Options;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Secrets;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Services.CommonBot;

    /// <summary>
    /// Bot framework http adapter instance.
    /// </summary>
    public class CCBotFrameworkHttpAdapter : BotFrameworkHttpAdapter, ICCBotFrameworkHttpAdapter
    {
        private readonly ICertificateProvider certificateProvider;
        private readonly string tenantId;

        /// <summary>
        /// Initializes a new instance of the <see cref="CCBotFrameworkHttpAdapter"/> class.
        /// </summary>
        /// <param name="credentialProvider">credential provider.</param>
        /// <param name="certificateProvider">certificate provider.</param>
        /// <param name="botOptions">The bot options, used to supply the explicit Azure AD tenant
        /// (channelAuthTenant) that this bot's SingleTenant Azure Bot resources require for token
        /// acquisition; see remarks on BuildCredentialsAsync below.</param>
        public CCBotFrameworkHttpAdapter(
            ICredentialProvider credentialProvider,
            ICertificateProvider certificateProvider,
            IOptions<BotOptions> botOptions)
            : base(credentialProvider)
        {
            this.certificateProvider = certificateProvider;
            this.tenantId = botOptions?.Value?.TenantId ?? throw new ArgumentNullException(nameof(botOptions));
        }

        /// <inheritdoc/>
        public async Task CreateConversationUsingCertificateAsync(string channelId, string serviceUrl, AppCredentials appCredentials, ConversationParameters conversationParameters, BotCallbackHandler callback, CancellationToken cancellationToken)
        {
            var cert = await this.certificateProvider.GetCertificateAsync(appCredentials.MicrosoftAppId);
            var options = new CertificateAppCredentialsOptions()
            {
                AppId = appCredentials.MicrosoftAppId,
                ClientCertificate = cert,
            };

            await this.CreateConversationAsync(channelId, serviceUrl, new CertificateAppCredentials(options) as AppCredentials, conversationParameters, callback, cancellationToken);
        }

        /// <inheritdoc/>
        public async Task CreateConversationUsingSecretAsync(string channelId, string serviceUrl, MicrosoftAppCredentials credentials, ConversationParameters conversationParameters, BotCallbackHandler callback, CancellationToken cancellationToken)
        {
            await this.CreateConversationAsync(channelId, serviceUrl, credentials, conversationParameters, callback, cancellationToken);
        }

        /// <inheritdoc/>
        /// <remarks>
        /// The base <see cref="BotFrameworkAdapter.BuildCredentialsAsync"/> implementation constructs
        /// <see cref="MicrosoftAppCredentials"/> using only (appId, password) - without an explicit
        /// channelAuthTenant. This bot's Azure Bot resources are configured as msaAppType=SingleTenant
        /// (required because Azure Bot Service has deprecated creating new MultiTenant bots), so MSAL
        /// token acquisition must be given the explicit tenant; otherwise it resolves to an unrelated
        /// tenant and fails with AADSTS700016 ("Application ... was not found in the directory ...").
        /// This override replicates the base secret-based credential construction but passes
        /// this.tenantId as the channelAuthTenant parameter.
        /// </remarks>
        protected override async Task<AppCredentials> BuildCredentialsAsync(string appId, string oAuthScope = null)
        {
            appId = appId ?? throw new ArgumentNullException(nameof(appId));

            if (this.certificateProvider.IsCertificateAuthenticationEnabled())
            {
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
            else
            {
                var appPassword = await this.CredentialProvider.GetAppPasswordAsync(appId);
                return new MicrosoftAppCredentials(appId, appPassword, this.tenantId, this.HttpClient, this.Logger, oAuthScope);
            }
        }
    }
}
