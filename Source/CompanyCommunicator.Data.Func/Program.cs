// <copyright file="Program.cs" company="Microsoft">
// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.
// </copyright>

namespace Microsoft.Teams.Apps.CompanyCommunicator.Data.Func
{
    using System;
    using System.Globalization;
    using Microsoft.Azure.Functions.Worker;
    using Microsoft.Bot.Builder.Integration.AspNet.Core;
    using Microsoft.Bot.Connector.Authentication;
    using Microsoft.Extensions.Configuration;
    using Microsoft.Extensions.DependencyInjection;
    using Microsoft.Extensions.Hosting;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Adapter;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Clients;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Extensions;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Repositories;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Repositories.ExportData;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Repositories.NotificationData;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Repositories.SentNotificationData;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Repositories.UserData;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Secrets;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Services.Blob;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Services.CommonBot;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Services.MessageQueues.DataQueue;
    using Microsoft.Teams.Apps.CompanyCommunicator.Data.Func.Services.FileCardServices;
    using Microsoft.Teams.Apps.CompanyCommunicator.Data.Func.Services.NotificationDataServices;

    /// <summary>
    /// Entry point for the isolated-worker Azure Functions host.
    /// Registers the same services that were previously registered in Startup.Configure
    /// for the in-process worker model.
    /// </summary>
    public static class Program
    {
        /// <summary>
        /// Main entry point.
        /// </summary>
        public static void Main()
        {
            // There are no HTTP-triggered functions in this project (only Service Bus and Timer
            // triggers), so the lighter-weight worker defaults are used instead of
            // ConfigureFunctionsWebApplication().
            var host = new HostBuilder()
                .ConfigureFunctionsWorkerDefaults()
                .ConfigureServices(services =>
                {
                    // Add all options set from configuration values.
                    services.AddOptions<RepositoryOptions>()
                        .Configure<IConfiguration>((repositoryOptions, configuration) =>
                        {
                            repositoryOptions.StorageAccountConnectionString =
                                configuration.GetValue<string>("StorageAccountConnectionString");

                            // Defaulting this value to true because the main app should ensure all
                            // tables exist. It is here as a possible configuration setting in
                            // case it needs to be set differently.
                            repositoryOptions.EnsureTableExists =
                                !configuration.GetValue<bool>("IsItExpectedThatTableAlreadyExists", true);

                            repositoryOptions.UseManagedIdentity =
                                configuration.GetValue<bool>("UseManagedIdentity");
                            repositoryOptions.StorageAccountName =
                                configuration.GetValue<string>("StorageAccountName");
                        });
                    services.AddOptions<BotOptions>()
                       .Configure<IConfiguration>((botOptions, configuration) =>
                       {
                           botOptions.UserAppId = configuration.GetValue<string>("UserAppId");
                           botOptions.UserAppPassword = configuration.GetValue<string>("UserAppPassword", string.Empty);
                           botOptions.UserAppCertName = configuration.GetValue<string>("UserAppCertName", string.Empty);
                           botOptions.AuthorAppId = configuration.GetValue<string>("AuthorAppId");
                           botOptions.AuthorAppPassword = configuration.GetValue<string>("AuthorAppPassword", string.Empty);
                           botOptions.AuthorAppCertName = configuration.GetValue<string>("AuthorAppCertName", string.Empty);
                           botOptions.GraphAppId = configuration.GetValue<string>("GraphAppId");
                           botOptions.GraphAppCertName = configuration.GetValue<string>("GraphAppCertName", string.Empty);
                           botOptions.UseCertificate = configuration.GetValue<bool>("UseCertificate", false);
                           botOptions.TenantId = configuration.GetValue<string>("TenantId");
                       });
                    services.AddOptions<CleanUpFileOptions>()
                       .Configure<IConfiguration>((cleanUpFileOptions, configuration) =>
                       {
                           cleanUpFileOptions.CleanUpFile =
                               configuration.GetValue<string>("CleanUpFile");
                       });
                    services.AddOptions<DataQueueMessageOptions>()
                        .Configure<IConfiguration>((dataQueueMessageOptions, configuration) =>
                        {
                            dataQueueMessageOptions.FirstTenMinutesRequeueMessageDelayInSeconds =
                                configuration.GetValue<double>("FirstTenMinutesRequeueMessageDelayInSeconds", 20);

                            dataQueueMessageOptions.RequeueMessageDelayInSeconds =
                                configuration.GetValue<double>("RequeueMessageDelayInSeconds", 120);
                        });

                    services.AddLocalization();
                    services.AddHttpClient();

                    var useManagedIdentity = bool.Parse(Environment.GetEnvironmentVariable("UseManagedIdentity"));
                    services.AddBlobClient(useManagedIdentity);
                    services.AddServiceBusClient(useManagedIdentity);

                    // Set current culture.
                    var culture = Environment.GetEnvironmentVariable("i18n:DefaultCulture");
                    CultureInfo.DefaultThreadCurrentCulture = new CultureInfo(culture);
                    CultureInfo.DefaultThreadCurrentUICulture = new CultureInfo(culture);

                    // Add bot services.
                    services.AddSingleton<UserAppCredentials>();
                    services.AddSingleton<ICredentialProvider, ConfigurationCredentialProvider>();
                    services.AddSingleton<ICCBotFrameworkHttpAdapter, CCBotFrameworkHttpAdapter>();
                    services.AddSingleton<BotFrameworkHttpAdapter>();

                    // Add Secrets.
                    var keyVaultUrl = Environment.GetEnvironmentVariable("KeyVault:Url");
                    services.AddSecretsProvider(keyVaultUrl);

                    // Add services.
                    services.AddSingleton<IFileCardService, FileCardService>();

                    // Add notification data services.
                    services.AddTransient<AggregateSentNotificationDataService>();
                    services.AddTransient<UpdateNotificationDataService>();

                    // Add repositories.
                    services.AddSingleton<INotificationDataRepository, NotificationDataRepository>();
                    services.AddSingleton<ISentNotificationDataRepository, SentNotificationDataRepository>();
                    services.AddSingleton<IUserDataRepository, UserDataRepository>();
                    services.AddSingleton<IExportDataRepository, ExportDataRepository>();
                    services.AddTransient<TableRowKeyGenerator>();

                    // Add service bus message queues.
                    services.AddSingleton<IDataQueue, DataQueue>();

                    services.AddTransient<IBlobStorageProvider, BlobStorageProvider>();
                    services.AddTransient<IStorageClientFactory, StorageClientFactory>();

                    // Preserve Application Insights telemetry behavior from the in-process worker,
                    // where the Functions host wired this up automatically.
                    services.AddApplicationInsightsTelemetryWorkerService();
                    services.ConfigureFunctionsApplicationInsights();
                })
                .Build();

            host.Run();
        }
    }
}
