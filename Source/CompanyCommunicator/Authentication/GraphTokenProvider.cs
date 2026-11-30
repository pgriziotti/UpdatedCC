// <copyright file="GraphTokenProvider.cs" company="Microsoft">
// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.
// </copyright>

namespace Microsoft.Teams.Apps.CompanyCommunicator.Authentication
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Microsoft.Identity.Web;
    using Microsoft.Kiota.Abstractions;
    using Microsoft.Kiota.Abstractions.Authentication;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Services.MicrosoftGraph;

    /// <summary>
    /// Add Access Token to Graph Api.
    /// </summary>
    public class GraphTokenProvider : IAuthenticationProvider
    {
        private readonly ITokenAcquisition tokenAcquisition;

        /// <summary>
        /// Initializes a new instance of the <see cref="GraphTokenProvider"/> class.
        /// </summary>
        /// <param name="tokenAcquisition">MSAL.NET token acquisition service.</param>
        public GraphTokenProvider(ITokenAcquisition tokenAcquisition)
        {
            this.tokenAcquisition = tokenAcquisition ?? throw new ArgumentNullException(nameof(tokenAcquisition));
        }

        /// <summary>
        /// Intercepts the outgoing Graph request and adds the access token.
        /// </summary>
        /// <param name="request">Represents a RequestInformation.</param>
        /// <param name="additionalAuthenticationContext">Additional authentication context.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>asynchronous operation.</returns>
        public async Task AuthenticateRequestAsync(
            RequestInformation request,
            Dictionary<string, object> additionalAuthenticationContext = null,
            CancellationToken cancellationToken = default)
        {
            var permissionType = this.ExtractPermissionType(request.Headers);
            string accessToken = await this.GetAccessToken(permissionType);
            request.Headers.Remove(Common.Constants.PermissionTypeKey);

            // Append the access token to the request.
            request.Headers.TryAdd(
                "Authorization",
                $"{Common.Constants.BearerAuthorizationScheme} {accessToken}");
        }

        private async Task<string> GetAccessToken(string permissionType)
        {
            string accessToken;
            if (permissionType.Equals(GraphPermissionType.Application.ToString(), StringComparison.CurrentCultureIgnoreCase))
            {
                // we use MSAL.NET to get a token to call the API for application
                accessToken = await this.tokenAcquisition.GetAccessTokenForAppAsync(Common.Constants.ScopeDefault);
            }
            else
            {
                // we use MSAL.NET to get a token to call the API On Behalf Of the current user
                accessToken = await this.tokenAcquisition.GetAccessTokenForUserAsync(new string[] { Common.Constants.ScopeDefault });
            }

            return accessToken;
        }

        private string ExtractPermissionType(RequestHeaders headers)
        {
            if (headers != null && headers.ContainsKey(Common.Constants.PermissionTypeKey))
            {
                var permissionType = headers[Common.Constants.PermissionTypeKey].FirstOrDefault();
                return permissionType;
            }

            return string.Empty;
        }
    }
}
