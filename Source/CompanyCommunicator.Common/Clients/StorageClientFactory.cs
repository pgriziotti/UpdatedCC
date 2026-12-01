// <copyright file="StorageClientFactory.cs" company="Microsoft">
// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.
// </copyright>

namespace Microsoft.Teams.Apps.CompanyCommunicator.Common.Clients
{
    using System;
    using global::Azure.Core;
    using global::Azure.Identity;
    using global::Azure.Storage.Blobs;
    using Microsoft.Extensions.Options;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Repositories;

    /// <summary>
    /// Storage client factory.
    /// </summary>
    public class StorageClientFactory : IStorageClientFactory
    {
        private readonly string storageConnectionString;
        private readonly bool useManagedIdentity;
        private readonly string storageAccountName;

        /// <summary>
        /// Initializes a new instance of the <see cref="StorageClientFactory"/> class.
        /// </summary>
        /// <param name="repositoryOptions">User data repository.</param>
        public StorageClientFactory(IOptions<RepositoryOptions> repositoryOptions)
        {
            this.storageConnectionString = repositoryOptions.Value.StorageAccountConnectionString;
            this.useManagedIdentity = repositoryOptions.Value.UseManagedIdentity;
            this.storageAccountName = repositoryOptions.Value.StorageAccountName;
        }

        /// <inheritdoc/>
        public BlobContainerClient CreateBlobContainerClient()
        {
            return this.CreateBlobContainerClient(Constants.BlobContainerName);
        }

        /// <inheritdoc/>
        public BlobContainerClient CreateBlobContainerClient(string blobContainerName)
        {
            var options = new BlobClientOptions();

            // configure retries
            options.Retry.MaxRetries = 5; // default is 3
            options.Retry.Mode = RetryMode.Exponential; // default is fixed retry policy
            options.Retry.Delay = TimeSpan.FromSeconds(1); // default is 0.8s

            // Use Azure Managed Identity when the storage account has shared key access
            // (account key / connection string) disabled, mirroring the same flag used
            // for Table Storage in BaseRepository and for the Blob/Service Bus clients
            // registered in ServiceCollectionExtension.
            return this.useManagedIdentity
                ? new BlobContainerClient(
                    GetBlobContainerUri(this.storageAccountName, blobContainerName),
                    new DefaultAzureCredential(),
                    options)
                : new BlobContainerClient(
                    this.storageConnectionString,
                    blobContainerName,
                    options);
        }

        private static Uri GetBlobContainerUri(string storageAccountName, string blobContainerName)
        {
            return new Uri($"https://{storageAccountName}.blob.core.windows.net/{blobContainerName}");
        }
    }
}
