// <copyright file="BotOptions.cs" company="Microsoft">
// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.
// </copyright>

namespace Microsoft.Teams.Apps.CompanyCommunicator.Common.Services.CommonBot
{
    /// <summary>
    /// Options used for holding meta data for the bot.
    /// </summary>
    public class BotOptions
    {
        /// <summary>
        /// Gets or sets the User app ID for the user bot.
        /// </summary>
        public string UserAppId { get; set; }

        /// <summary>
        /// Gets or sets the User app password for the user bot.
        /// </summary>
        public string UserAppPassword { get; set; }

        /// <summary>
        /// Gets or sets the Azure AD tenant ID that the User and Author bot app registrations belong to.
        /// Required because the Azure Bot resources for this app are configured as SingleTenant
        /// (msaAppType=SingleTenant), so MicrosoftAppCredentials must be given an explicit
        /// channelAuthTenant matching msaAppTenantId - without it, token acquisition resolves to the
        /// wrong (multi-tenant) authority and fails with AADSTS700016.
        /// </summary>
        public string TenantId { get; set; }

        /// <summary>
        /// Gets or sets the Author app ID for the author bot.
        /// </summary>
        public string AuthorAppId { get; set; }

        /// <summary>
        /// Gets or sets the Author app password for the author bot.
        /// </summary>
        public string AuthorAppPassword { get; set; }

        /// <summary>
        /// Gets or sets the Graph app ID for the author bot.
        /// </summary>
        public string GraphAppId { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether to use certificates.
        /// </summary>
        public bool UseCertificate { get; set; }

        /// <summary>
        /// Gets or sets the certificate name of the author app.
        /// </summary>
        public string AuthorAppCertName { get; set; }

        /// <summary>
        /// Gets or sets the certificate name of the user app.
        /// </summary>
        public string UserAppCertName { get; set; }

        /// <summary>
        /// Gets or sets the certificate name of the graph app.
        /// </summary>
        public string GraphAppCertName { get; set; }

        /// <summary>
        /// Gets or sets the TargetingEnabled flag for the author bot.
        /// </summary>
        public string TargetingEnabled { get; set; }

        /// <summary>
        /// Gets or sets the MasterAdminUpns flag for the author bot.
        /// </summary>
        public string MasterAdminUpns { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether gets or sets the ImageUploadBlobStorage flag for the author bot.
        /// </summary>
        public bool ImageUploadBlobStorage { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether gets or sets the DisableReadTracking flag.
        /// </summary>
        public bool DisableReadTracking { get; set; }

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
