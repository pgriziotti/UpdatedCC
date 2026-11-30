// <copyright file="MockAuthenticationHelper.cs" company="Microsoft">
// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.
// </copyright>

namespace Microsoft.Teams.App.CompanyCommunicator.Common.Test.Services.Mock
{
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Microsoft.Kiota.Abstractions;
    using Microsoft.Kiota.Abstractions.Authentication;

    /// <summary>
    /// Mocking Authentication Provider.
    /// </summary>
    public class MockAuthenticationHelper : IAuthenticationProvider
    {
        /// <summary>
        /// Mock authenticate request.
        /// </summary>
        /// <param name="request">Represents a RequestInformation.</param>
        /// <param name="additionalAuthenticationContext">Additional authentication context.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>asynchronous operation.</returns>
        public Task AuthenticateRequestAsync(
            RequestInformation request,
            Dictionary<string, object> additionalAuthenticationContext = null,
            CancellationToken cancellationToken = default)
        {
            return Task.CompletedTask;
        }
    }
}
