// <copyright file="ChatsService.cs" company="Microsoft">
// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.
// </copyright>

namespace Microsoft.Teams.Apps.CompanyCommunicator.Common.Services.MicrosoftGraph
{
    using System;
    using System.Threading.Tasks;
    using Microsoft.Graph;
    using Microsoft.Kiota.Http.HttpClientLibrary.Middleware.Options;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Policies;

    /// <summary>
    /// Chats Service.
    /// </summary>
    internal class ChatsService : IChatsService
    {
        private readonly GraphServiceClient graphServiceClient;
        private readonly IAppManagerService appManagerService;

        /// <summary>
        /// Initializes a new instance of the <see cref="ChatsService"/> class.
        /// </summary>
        /// <param name="graphServiceClient">Graph service client.</param>
        /// <param name="appManagerService">App manager service.</param>
        internal ChatsService(
            GraphServiceClient graphServiceClient,
            IAppManagerService appManagerService)
        {
            this.graphServiceClient = graphServiceClient ?? throw new ArgumentNullException(nameof(graphServiceClient));
            this.appManagerService = appManagerService ?? throw new ArgumentNullException(nameof(appManagerService));
        }

        /// <inheritdoc/>
        public async Task<string> GetChatThreadIdAsync(string userId, string appId)
        {
            if (string.IsNullOrWhiteSpace(userId))
            {
                throw new ArgumentNullException(nameof(userId));
            }

            if (string.IsNullOrWhiteSpace(appId))
            {
                throw new ArgumentNullException(nameof(appId));
            }

            var installationId = await this.appManagerService.GetAppInstallationIdForUserAsync(appId, userId);
            var retryPolicy = PollyPolicy.GetGraphRetryPolicy(GraphConstants.MaxRetry);
            var chat = await retryPolicy.ExecuteAsync(async () => await this.graphServiceClient.Users[userId]
                .Teamwork
                .InstalledApps[installationId]
                .Chat
                .GetAsync(requestConfiguration =>
                {
                    requestConfiguration.Options.Add(new RetryHandlerOption { MaxRetry = GraphConstants.MaxRetry });
                }));

            return chat?.Id;
        }
    }
}
