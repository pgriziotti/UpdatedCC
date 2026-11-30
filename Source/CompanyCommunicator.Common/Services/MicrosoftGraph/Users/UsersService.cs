// <copyright file="UsersService.cs" company="Microsoft">
// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.
// </copyright>

namespace Microsoft.Teams.Apps.CompanyCommunicator.Common.Services.MicrosoftGraph
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Net.Http;
    using System.Text;
    using System.Threading.Tasks;
    using Microsoft.Graph;
    using Microsoft.Graph.Models;
    using Microsoft.Graph.Models.ODataErrors;
    using Microsoft.Kiota.Http.HttpClientLibrary.Middleware.Options;
    using Newtonsoft.Json.Linq;

    /// <summary>
    /// Users service.
    /// </summary>
    internal class UsersService : IUsersService
    {
        private const string TeamsLicenseId = "57ff2da0-773e-42df-b2af-ffb7a2317929";

        private readonly GraphServiceClient graphServiceClient;

        /// <summary>
        /// Initializes a new instance of the <see cref="UsersService"/> class.
        /// </summary>
        /// <param name="graphServiceClient">graph service client.</param>
        internal UsersService(GraphServiceClient graphServiceClient)
        {
            this.graphServiceClient = graphServiceClient ?? throw new ArgumentNullException(nameof(graphServiceClient));
        }

        /// <inheritdoc/>
        public async Task<IEnumerable<User>> GetBatchByUserIds(IEnumerable<IEnumerable<string>> userIdsByGroups)
        {
            if (userIdsByGroups == null)
            {
                throw new ArgumentNullException(nameof(userIdsByGroups));
            }

            var users = new List<User>();
            var batches = this.GetBatchRequest(userIdsByGroups);
            foreach (var batchRequestContent in batches)
            {
                var response = await this.graphServiceClient
                    .Batch
                    .PostAsync(batchRequestContent);

                Dictionary<string, HttpResponseMessage> responses = await response.GetResponsesAsync();

                foreach (string key in responses.Keys)
                {
                    HttpResponseMessage httpResponse = default;
                    try
                    {
                        httpResponse = await response.GetResponseByIdAsync(key);
                        if (httpResponse == null)
                        {
                            throw new ArgumentNullException(nameof(httpResponse));
                        }

                        httpResponse.EnsureSuccessStatusCode();
                        var responseContent = await httpResponse.Content.ReadAsStringAsync();
                        JObject content = JObject.Parse(responseContent);
                        var userstemp = content["value"]
                            .Children()
                            .OfType<JObject>()
                            .Select(obj => obj.ToObject<User>());
                        if (userstemp == null)
                        {
                            continue;
                        }

                        users.AddRange(userstemp);
                    }
                    catch (HttpRequestException httpRequestException)
                    {
                        var error = new MainError
                        {
                            Code = httpResponse.StatusCode.ToString(),
                            Message = httpResponse.ReasonPhrase,
                        };
                        throw new ODataError
                        {
                            Error = error,
                            ResponseStatusCode = (int)httpResponse.StatusCode,
                            ResponseHeaders = httpResponse.Headers.ToDictionary(h => h.Key, h => h.Value),
                        };
                    }
                    finally
                    {
                        if (httpResponse != null)
                        {
                            httpResponse.Dispose();
                        }
                    }
                }
            }

            return users;
        }

        /// <inheritdoc/>
        public async IAsyncEnumerable<IEnumerable<User>> GetUsersAsync(string filter = null)
        {
            var graphResult = await this.graphServiceClient
                    .Users
                    .GetAsync(requestConfiguration =>
                    {
                        requestConfiguration.QueryParameters.Filter = filter;
                        requestConfiguration.QueryParameters.Select = new[] { "id", "displayName", "userPrincipalName" };
                        requestConfiguration.Options.Add(new RetryHandlerOption { MaxRetry = GraphConstants.MaxRetry });
                    });
            yield return graphResult.Value;
            var nextLink = graphResult.OdataNextLink;
            while (!string.IsNullOrEmpty(nextLink))
            {
                graphResult = await this.graphServiceClient.Users.WithUrl(nextLink).GetAsync();
                yield return graphResult.Value;
                nextLink = graphResult.OdataNextLink;
            }
        }

        /// <inheritdoc/>
        public async Task<User> GetUserAsync(string userId)
        {
            var graphResult = await this.graphServiceClient
                    .Users[userId]
                    .GetAsync(requestConfiguration =>
                    {
                        requestConfiguration.QueryParameters.Select = new[] { "id", "displayName", "userPrincipalName", "userType" };
                        requestConfiguration.Options.Add(new RetryHandlerOption { MaxRetry = GraphConstants.MaxRetry });
                    });
            return graphResult;
        }

        /// <inheritdoc/>
        public async Task<(IEnumerable<User>, string)> GetAllUsersAsync(string deltaLink = null)
        {
            var users = new List<User>();
            Microsoft.Graph.Users.Delta.DeltaGetResponse collectionPage;
            if (string.IsNullOrEmpty(deltaLink))
            {
                collectionPage = await this.graphServiceClient
                    .Users
                    .Delta
                    .GetAsDeltaGetResponseAsync(requestConfiguration =>
                    {
                        requestConfiguration.QueryParameters.Select = new[] { "id", "displayName", "userPrincipalName", "userType" };
                        requestConfiguration.QueryParameters.Top = GraphConstants.MaxPageSize;
                        requestConfiguration.Options.Add(new RetryHandlerOption { MaxRetry = GraphConstants.MaxRetry });
                    });
            }
            else
            {
                collectionPage = await this.graphServiceClient
                    .Users
                    .Delta
                    .WithUrl(deltaLink)
                    .GetAsDeltaGetResponseAsync(requestConfiguration =>
                    {
                        requestConfiguration.Options.Add(new RetryHandlerOption { MaxRetry = GraphConstants.MaxRetry });
                    });
            }

            users.AddRange(collectionPage.Value ?? new List<User>());

            var nextLink = collectionPage.OdataNextLink;
            while (!string.IsNullOrEmpty(nextLink))
            {
                collectionPage = await this.graphServiceClient
                    .Users
                    .Delta
                    .WithUrl(nextLink)
                    .GetAsDeltaGetResponseAsync(requestConfiguration =>
                    {
                        requestConfiguration.Options.Add(new RetryHandlerOption { MaxRetry = GraphConstants.MaxRetry });
                    });

                users.AddRange(collectionPage.Value ?? new List<User>());
                nextLink = collectionPage.OdataNextLink;
            }

            return (users, collectionPage.OdataDeltaLink);
        }

        /// <inheritdoc/>
        public async Task<bool> HasTeamsLicenseAsync(string userId)
        {
            if (string.IsNullOrEmpty(userId))
            {
                throw new ArgumentNullException(nameof(userId));
            }

            var licenseCollection = await this.graphServiceClient
                .Users[userId]
                .LicenseDetails
                .GetAsync(requestConfiguration =>
                {
                    requestConfiguration.QueryParameters.Top = GraphConstants.MaxPageSize;
                    requestConfiguration.Options.Add(new RetryHandlerOption { MaxRetry = GraphConstants.MaxRetry });
                });

            if (this.HasTeamsLicense(licenseCollection.Value))
            {
                return true;
            }

            var nextLink = licenseCollection.OdataNextLink;
            while (!string.IsNullOrEmpty(nextLink))
            {
                licenseCollection = await this.graphServiceClient
                    .Users[userId]
                    .LicenseDetails
                    .WithUrl(nextLink)
                    .GetAsync();

                if (this.HasTeamsLicense(licenseCollection.Value))
                {
                    return true;
                }

                nextLink = licenseCollection.OdataNextLink;
            }

            return false;
        }

        private string GetUserIdFilter(IEnumerable<string> userIds)
        {
            StringBuilder filterUserIds = new StringBuilder();
            foreach (var id in userIds)
            {
                if (!string.IsNullOrEmpty(filterUserIds.ToString()))
                {
                    filterUserIds.Append(" or ");
                }

                filterUserIds.Append($"id eq '{id}'");
            }

            return filterUserIds.ToString();
        }

        private IEnumerable<BatchRequestContent> GetBatchRequest(IEnumerable<IEnumerable<string>> userIdsByGroups)
        {
            var batches = new List<BatchRequestContent>();
            int maxNoBatchItems = 20;

            var batchRequestContent = new BatchRequestContent(this.graphServiceClient);
            int requestId = 1;

            foreach (var userIds in userIdsByGroups)
            {
                if (userIds.Count() == 0)
                {
                    continue;
                }

                if (userIds.Count() > 15)
                {
                    throw new InvalidOperationException("The id count should be less than or equal to 15");
                }

                var filterUserIds = this.GetUserIdFilter(userIds);
                var httpRequestMessage = new HttpRequestMessage(HttpMethod.Get, $"https://graph.microsoft.com/v1.0/users?$filter={filterUserIds}&$select=id,displayName,userPrincipalName,userType");
                batchRequestContent.AddBatchRequestStep(new BatchRequestStep(requestId.ToString(), httpRequestMessage, null));

                if (batchRequestContent.BatchRequestSteps.Count() % maxNoBatchItems == 0)
                {
                    batches.Add(batchRequestContent);
                    batchRequestContent = new BatchRequestContent(this.graphServiceClient);
                }

                requestId++;
            }

            if (batchRequestContent.BatchRequestSteps.Count > 0 && batchRequestContent.BatchRequestSteps.Count < maxNoBatchItems)
            {
                batches.Add(batchRequestContent);
            }

            return batches;
        }

        private bool HasTeamsLicense(IEnumerable<LicenseDetails> licenseCollection)
        {
            if (licenseCollection == null)
            {
                return false;
            }

            foreach (var license in licenseCollection)
            {
                if (license.ServicePlans == null)
                {
                    continue;
                }

                if (license.ServicePlans.Any(sp => string.Equals(sp.ServicePlanId?.ToString(), TeamsLicenseId)))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
