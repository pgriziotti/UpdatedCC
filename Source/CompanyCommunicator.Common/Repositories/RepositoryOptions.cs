// <copyright file="RepositoryOptions.cs" company="Microsoft">
// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.
// </copyright>

namespace Microsoft.Teams.Apps.CompanyCommunicator.Common.Repositories
{
    /// <summary>
    /// Options used for creating repositories.
    /// </summary>
    public class RepositoryOptions
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="RepositoryOptions"/> class.
        /// </summary>
        public RepositoryOptions()
        {
            // Default this option to true as ensuring the table exists is technically
            // more robust.
            this.EnsureTableExists = true;
        }

        /// <summary>
        /// Gets or sets the storage account connection string.
        /// </summary>
        public string StorageAccountConnectionString { get; set; }

        /// <summary>
        /// Gets or sets the storage account name. Used to build the table service endpoint
        /// (https://{StorageAccountName}.table.core.windows.net) when <see cref="UseManagedIdentity"/>
        /// is true. Not needed when authenticating via connection string.
        /// </summary>
        public string StorageAccountName { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the table should be created
        /// if it does not already exist.
        /// </summary>
        public bool EnsureTableExists { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether to authenticate to Azure Table Storage
        /// using Azure Managed Identity (via <see cref="global::Azure.Identity.DefaultAzureCredential"/>)
        /// instead of the storage account connection string/key. This mirrors the same flag used
        /// for Blob and Service Bus clients, and is required when the storage account has
        /// <c>allowSharedKeyAccess</c> disabled.
        /// </summary>
        public bool UseManagedIdentity { get; set; }
    }
}
