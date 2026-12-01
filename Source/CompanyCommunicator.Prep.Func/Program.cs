// <copyright file="Program.cs" company="Microsoft">
// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.
// </copyright>

namespace Microsoft.Teams.Apps.CompanyCommunicator.Prep.Func
{
    using System;
    using System.Globalization;
    using global::Azure.Core.Serialization;
    using Microsoft.Azure.Functions.Worker;
    using Microsoft.Bot.Builder.Integration.AspNet.Core;
    using Microsoft.Bot.Connector.Authentication;
    using Microsoft.Extensions.Configuration;
    using Microsoft.Extensions.DependencyInjection;
    using Microsoft.Extensions.Hosting;
    using Microsoft.Graph;
    using Microsoft.Identity.Client;
    using Microsoft.Kiota.Abstractions.Authentication;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Adapter;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Clients;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Extensions;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Repositories;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Repositories.ExportData;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Repositories.NotificationData;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Repositories.SentNotificationData;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Repositories.TeamData;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Repositories.UserData;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Secrets;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Services;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Services.AdaptiveCard;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Services.Blob;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Services.CommonBot;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Services.MessageQueues.DataQueue;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Services.MessageQueues.ExportQueue;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Services.MessageQueues.SendQueue;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Services.MicrosoftGraph;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Services.Recipients;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Services.Teams;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Services.User;
    using Microsoft.Teams.Apps.CompanyCommunicator.Prep.Func.Export.Streams;
    using Microsoft.Teams.Apps.CompanyCommunicator.Prep.Func.PreparingToSend;

    /// <summary>
    /// Entry point for the isolated worker process. Registers the same services that were
    /// previously registered by the in-process <c>Startup</c> (<c>FunctionsStartup</c>) class.
    /// </summary>
    public static class Program
    {
        /// <summary>
        /// Application entry point.
        /// </summary>
        public static void Main()
        {
            var host = new HostBuilder()
                .ConfigureFunctionsWebApplication()
                .ConfigureServices(services =>
                {
                    // Use Newtonsoft.Json (instead of the isolated worker's default System.Text.Json)
                    // for the Azure Functions worker's object serializer so that Durable Functions
                    // orchestrator/activity input and output serialization (including tuple-typed
                    // activity inputs and Microsoft.Graph model types) behaves the same as it did
                    // in-process.
                    services.Configure<WorkerOptions>(workerOptions =>
                    {
                        workerOptions.Serializer = new NewtonsoftJsonObjectSerializer();
                    });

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
                                !configuration.GetValue<bool>("IsItExpectedThatTableAlreadyExists", false);

                            repositoryOptions.UseManagedIdentity =
                                configuration.GetValue<bool>("UseManagedIdentity");
                            repositoryOptions.StorageAccountName =
                                configuration.GetValue<string>("StorageAccountName");
                        });
                    services.AddOptions<BotOptions>()
                        .Configure<IConfiguration>((botOptions, configuration) =>
                        {
                            botOptions.UserAppId =
                                configuration.GetValue<string>("UserAppId");
                            botOptions.UserAppPassword =
                                configuration.GetValue<string>("UserAppPassword", string.Empty);
                            botOptions.AuthorAppId =
                                configuration.GetValue<string>("AuthorAppId");
                            botOptions.AuthorAppPassword =
                                configuration.GetValue<string>("AuthorAppPassword", string.Empty);
                            botOptions.GraphAppId =
                                configuration.GetValue<string>("GraphAppId");
                            botOptions.UseCertificate =
                                configuration.GetValue<bool>("UseCertificate", false);
                            botOptions.AuthorAppCertName =
                                configuration.GetValue<string>("AuthorAppCertName", string.Empty);
                            botOptions.UserAppCertName =
                                configuration.GetValue<string>("UserAppCertName", string.Empty);
                            botOptions.GraphAppCertName =
                                configuration.GetValue<string>("GraphAppCertName", string.Empty);
                            botOptions.TenantId =
                                configuration.GetValue<string>("TenantId");
                        });
                    services.AddOptions<DataQueueMessageOptions>()
                        .Configure<IConfiguration>((dataQueueMessageOptions, configuration) =>
                        {
                            dataQueueMessageOptions.MessageDelayInSeconds =
                                configuration.GetValue<int>("DataQueueMessageDelayInSeconds", 5);
                        });

                    services.AddOptions<TeamsConversationOptions>()
                        .Configure<IConfiguration>((options, configuration) =>
                        {
                            options.ProactivelyInstallUserApp =
                                configuration.GetValue<bool>("ProactivelyInstallUserApp", true);

                            options.MaxAttemptsToCreateConversation =
                                configuration.GetValue<int>("MaxAttemptsToCreateConversation", 2);
                        });

                    services.AddLocalization();

                    var useManagedIdentity = bool.Parse(Environment.GetEnvironmentVariable("UseManagedIdentity"));
                    services.AddBlobClient(useManagedIdentity);
                    services.AddServiceBusClient(useManagedIdentity);

                    // Set current culture.
                    var culture = Environment.GetEnvironmentVariable("i18n:DefaultCulture");
                    CultureInfo.DefaultThreadCurrentCulture = new CultureInfo(culture);
                    CultureInfo.DefaultThreadCurrentUICulture = new CultureInfo(culture);

                    // Add bot services.
                    services.AddSingleton<UserAppCredentials>();
                    services.AddSingleton<AuthorAppCredentials>();
                    services.AddSingleton<ICredentialProvider, ConfigurationCredentialProvider>();
                    services.AddSingleton<ICCBotFrameworkHttpAdapter, CCBotFrameworkHttpAdapter>();
                    services.AddSingleton<BotFrameworkHttpAdapter>();

                    // Add repositories.
                    services.AddSingleton<INotificationDataRepository, NotificationDataRepository>();
                    services.AddSingleton<ISendingNotificationDataRepository, SendingNotificationDataRepository>();
                    services.AddSingleton<ISentNotificationDataRepository, SentNotificationDataRepository>();
                    services.AddSingleton<IUserDataRepository, UserDataRepository>();
                    services.AddSingleton<ITeamDataRepository, TeamDataRepository>();
                    services.AddSingleton<IExportDataRepository, ExportDataRepository>();
                    services.AddSingleton<IAppConfigRepository, AppConfigRepository>();

                    // Add service bus message queues.
                    services.AddSingleton<ISendQueue, SendQueue>();
                    services.AddSingleton<IDataQueue, DataQueue>();
                    services.AddSingleton<IExportQueue, ExportQueue>();

                    // Add miscellaneous dependencies.
                    services.AddTransient<TableRowKeyGenerator>();
                    services.AddTransient<AdaptiveCardCreator>();
                    services.AddTransient<IAppSettingsService, AppSettingsService>();
                    services.AddTransient<IStorageClientFactory, StorageClientFactory>();
                    services.AddTransient<IUserTypeService, UserTypeService>();
                    services.AddTransient<IRecipientsService, RecipientsService>();
                    services.AddTransient<IStorageClientFactory, StorageClientFactory>();
                    services.AddTransient<IBlobStorageProvider, BlobStorageProvider>();

                    // Add Teams services.
                    services.AddTransient<ITeamMembersService, TeamMembersService>();
                    services.AddTransient<IConversationService, ConversationService>();

                    // Add Secrets.
                    var keyVaultUrl = Environment.GetEnvironmentVariable("KeyVault:Url");
                    services.AddSecretsProvider(keyVaultUrl);

                    // Add graph services.
                    AddGraphServices(services);

                    services.AddTransient<IDataStreamFacade, DataStreamFacade>();
                })
                .Build();

            host.Run();
        }

        /// <summary>
        /// Adds Graph Services and related dependencies.
        /// </summary>
        /// <param name="services">The service collection.</param>
        private static void AddGraphServices(IServiceCollection services)
        {
            // Options
            services.AddOptions<ConfidentialClientApplicationOptions>().
                Configure<IConfiguration>((confidentialClientApplicationOptions, configuration) =>
                {
                    confidentialClientApplicationOptions.ClientId = configuration.GetValue<string>("GraphAppId");
                    confidentialClientApplicationOptions.ClientSecret = configuration.GetValue<string>("GraphAppPassword", string.Empty);
                    confidentialClientApplicationOptions.TenantId = configuration.GetValue<string>("TenantId");
                });

            // Graph Token Services
            var useClientCertificates = bool.Parse(Environment.GetEnvironmentVariable("UseCertificate") ?? "false");

            services.AddConfidentialClient(useClientCertificates);

            services.AddSingleton<IAuthenticationProvider, MsalAuthenticationProvider>();

            // Add Graph Clients.
            services.AddSingleton<GraphServiceClient>(
                serviceProvider =>
                new GraphServiceClient(serviceProvider.GetRequiredService<IAuthenticationProvider>()));

            // Add Service Factory
            services.AddSingleton<IGraphServiceFactory, GraphServiceFactory>();

            // Add Graph Services
            services.AddScoped<IUsersService>(sp => sp.GetRequiredService<IGraphServiceFactory>().GetUsersService());
            services.AddScoped<IGroupMembersService>(sp => sp.GetRequiredService<IGraphServiceFactory>().GetGroupMembersService());
            services.AddScoped<IAppManagerService>(sp => sp.GetRequiredService<IGraphServiceFactory>().GetAppManagerService());
            services.AddScoped<IChatsService>(sp => sp.GetRequiredService<IGraphServiceFactory>().GetChatsService());
        }
    }
}
