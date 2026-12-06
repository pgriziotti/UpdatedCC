// <copyright file="UserAppOptions.cs" company="Microsoft">
// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.
// </copyright>

namespace Microsoft.Teams.Apps.CompanyCommunicator.Controllers.Options
{
    /// <summary>
    /// User app options.
    /// </summary>
    public class UserAppOptions
    {
        /// <summary>
        /// Gets or sets a value indicating whether user app should be proactively installed.
        /// </summary>
        public bool ProactivelyInstallUserApp { get; set; }

        /// <summary>
        /// Gets or sets User app's external Id (id in the manifest).
        /// </summary>
        public string UserAppExternalId { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the images should be uploaded to Azure Blob Storage.
        /// </summary>
        public bool ImageUploadBlobStorage { get; set; }

        /// <summary>
        /// Gets or sets a value indicating how much time the SAS token is valid to access the images uploaded to Azure Blob Storage.
        /// </summary>
        public int ImageUploadBlobStorageSasDurationHours { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether get or sets a value indicating if the tracking is disabled or not.
        /// </summary>
        public bool DisableReadTracking { get; set; }

        /// <summary>
        /// Gets or sets the maximum number of teams you can select to receive a message.
        /// </summary>
        public int MaxNumberOfTeams { get; set; }

        /// <summary>
        /// Gets or sets the App Uri to be used for user tracking operations (read and button tracking)
        /// </summary>
        public string AppBaseUri { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the "Send to the General channel of specific teams" audience
        /// option is enabled. Defaults to true (enabled) when not present in configuration, for backward compatibility.
        /// </summary>
        public bool EnableSendToTeams { get; set; } = true;

        /// <summary>
        /// Gets or sets a value indicating whether the "Send in chat to members of the following teams" audience
        /// option is enabled. Defaults to true (enabled) when not present in configuration, for backward compatibility.
        /// </summary>
        public bool EnableSendToRosters { get; set; } = true;

        /// <summary>
        /// Gets or sets a value indicating whether the "Send in chat to everyone" audience option is enabled.
        /// Defaults to true (enabled) when not present in configuration, for backward compatibility.
        /// </summary>
        public bool EnableSendToAllUsers { get; set; } = true;

        /// <summary>
        /// Gets or sets a value indicating whether the "Send in chat to members of M365/Distribution/Security
        /// groups" audience option is enabled. Defaults to true (enabled) when not present in configuration,
        /// for backward compatibility.
        /// </summary>
        public bool EnableSendToGroups { get; set; } = true;

        /// <summary>
        /// Gets or sets a value indicating whether the "Send in chat to a list of users provided in a CSV file"
        /// audience option is enabled. Defaults to true (enabled) when not present in configuration,
        /// for backward compatibility.
        /// </summary>
        public bool EnableSendToCsv { get; set; } = true;

        /// <summary>
        /// Gets or sets a value indicating whether the "Export detailed results" feature is enabled.
        /// Defaults to true (enabled) when not present in configuration, for backward compatibility.
        /// </summary>
        public bool EnableExportReport { get; set; } = true;
    }
}
