// <copyright file="Program.cs" company="Microsoft">
// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.
// </copyright>

namespace Microsoft.Teams.Apps.CompanyCommunicator.Send.Func
{
    using System;
    using System.Globalization;
    using Microsoft.Azure.Functions.Worker;
    using Microsoft.Bot.Builder.Integration.AspNet.Core;
    using Microsoft.Bot.Connector.Authentication;
    using Microsoft.Extensions.Caching.Memory;
    using Microsoft.Extensions.Configuration;
    using Microsoft.Extensions.DependencyInjection;
    using Microsoft.Extensions.Hosting;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Adapter;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Clients;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Extensions;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Repositories;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Repositories.NotificationData;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Repositories.SentNotificationData;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Secrets;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Services.Blob;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Services.CommonBot;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Services.MessageQueues.SendQueue;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Services.Teams;
    using Microsoft.Teams.Apps.CompanyCommunicator.Send.Func.Services;

    /// <summary>
    /// Entry point for the isolated worker Azure Functions host.
    /// </summary>
    public static class Program
    {
        /// <summary>
        /// Main entry point. Registers services in DI container of the Azure functions system,
        /// replicating the registrations previously performed by Startup.Configure in the
        /// in-process worker model.
        /// </summary>
        public static void Main()
        {
            var host = new HostBuilder()
                .ConfigureFunctionsWorkerDefaults()
                .ConfigureServices(services =>
                {
                    // Add all options set from configuration values.
                    services.AddOptions<SendFunctionOptions>()
                        .Configure<IConfiguration>((companyCommunicatorSendFunctionOptions, configuration) =>
                        {
                            companyCommunicatorSendFunctionOptions.MaxNumberOfAttempts =
                                configuration.GetValue<int>("MaxNumberOfAttempts", 1);

                            companyCommunicatorSendFunctionOptions.SendRetryDelayNumberOfSeconds =
                                configuration.GetValue<double>("SendRetryDelayNumberOfSeconds", 660);
                        });
                    services.AddOptions<BotOptions>()
                        .Configure<IConfiguration>((botOptions, configuration) =>
                        {
                            botOptions.UserAppId = configuration.GetValue<string>("UserAppId");
                            botOptions.UserAppPassword = configuration.GetValue<string>("UserAppPassword", string.Empty);
                            botOptions.UserAppCertName = configuration.GetValue<string>("UserAppCertName", string.Empty);
                            botOptions.AuthorAppId = configuration.GetValue<string>("AuthorAppId");
                            botOptions.AuthorAppCertName = configuration.GetValue<string>("AuthorAppCertName", string.Empty);
                            botOptions.GraphAppId = configuration.GetValue<string>("GraphAppId");
                            botOptions.GraphAppCertName = configuration.GetValue<string>("GraphAppCertName", string.Empty);
                            botOptions.UseCertificate = configuration.GetValue<bool>("UseCertificate", false);
                            botOptions.TenantId = configuration.GetValue<string>("TenantId");
                        });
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

                    services.AddLocalization();

                    var useManagedIdentity = bool.Parse(Environment.GetEnvironmentVariable("UseManagedIdentity"));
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

                    // Add teams services.
                    services.AddTransient<IMessageService, MessageService>();

                    // Add repositories.
                    services.AddSingleton<ISendingNotificationDataRepository, SendingNotificationDataRepository>();
                    services.AddSingleton<IGlobalSendingNotificationDataRepository, GlobalSendingNotificationDataRepository>();
                    services.AddSingleton<ISentNotificationDataRepository, SentNotificationDataRepository>();
                    services.AddSingleton<INotificationDataRepository, NotificationDataRepository>();
                    services.AddTransient<TableRowKeyGenerator>();

                    // Add service bus message queues.
                    services.AddSingleton<ISendQueue, SendQueue>();

                    // Add the Notification service.
                    services.AddTransient<INotificationService, NotificationService>();
                    services.AddTransient<IStorageClientFactory, StorageClientFactory>();
                    services.AddTransient<IBlobStorageProvider, BlobStorageProvider>();

                    // Add the cache services
                    services.AddSingleton<IMemoryCache, MemoryCache>();

                    // Add Secrets.
                    var keyVaultUrl = Environment.GetEnvironmentVariable("KeyVault:Url");
                    services.AddSecretsProvider(keyVaultUrl);
                })
                .Build();

            host.Run();
        }
    }
}
