// <copyright file="FakeHttpMessageHandler.cs" company="Microsoft">
// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.
// </copyright>

namespace Microsoft.Teams.App.CompanyCommunicator.Common.Test.Services.Mock
{
    using System.Collections.Generic;
    using System.Net;
    using System.Net.Http;
    using System.Threading;
    using System.Threading.Tasks;
    using Newtonsoft.Json;

    /// <summary>
    /// Fake <see cref="HttpMessageHandler"/> used to stub out HTTP responses for Graph SDK v5's
    /// Kiota-based <see cref="HttpClient"/> pipeline, replacing the v3/v4 <c>IHttpProvider</c> test double.
    /// Responses are keyed by "{HttpMethod}:{RequestUri}", matching the previous <c>MockHttpProvider</c> behavior.
    /// </summary>
    public class FakeHttpMessageHandler : HttpMessageHandler
    {
        /// <summary>
        /// Gets or sets response mapping with key, response.
        /// </summary>
        public Dictionary<string, object> Responses { get; set; } = new Dictionary<string, object>();

        /// <inheritdoc/>
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            string key = request.Method.ToString() + ":" + request.RequestUri.ToString();
            var response = new HttpResponseMessage(HttpStatusCode.OK);
            if (this.Responses.ContainsKey(key))
            {
                response.Content = new StringContent(JsonConvert.SerializeObject(this.Responses[key]));
            }
            else
            {
                response.Content = new StringContent(string.Empty);
            }

            return Task.FromResult(response);
        }
    }
}
