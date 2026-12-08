# Teams Company Communicator Reloaded — 6.0<br>Modernized Edition

![Company Communicator Reloaded](https://raw.githubusercontent.com/wiki/pgriziotti/company-communicator-reloaded/images/company-communicator-reloaded-banner.png)

| [Documentation / Wiki](https://github.com/pgriziotti/company-communicator-reloaded/wiki) | [Deployment guide (ARM, recommended)](https://github.com/pgriziotti/company-communicator-reloaded/wiki/Deployment-guide) | [Deployment guide (PowerShell)](https://github.com/pgriziotti/company-communicator-reloaded/wiki/Deployment-guide-powershell) | [Architecture](https://github.com/pgriziotti/company-communicator-reloaded/wiki/Solution-overview) | [What changed in 6.0](https://github.com/pgriziotti/company-communicator-reloaded/wiki/What-changed-in-6.0) |
| ---- | ---- | ---- | ---- | ---- |

Company Communicator is a custom Teams app that enables corporate teams to create and send messages intended for multiple teams or large number of employees over chat allowing organization to reach employees right where they collaborate. Use this template for multiple scenarios, such as new initiative announcements, employee onboarding, modern learning and development, or organization-wide broadcasts. 

The app provides an easy interface for designated users to create, preview, collaborate and send messages. It's also a foundation for building custom targeted communication capabilities, such as custom telemetry on how many users acknowledged or interacted with a message.

![Company Communicator compose message screen](https://raw.githubusercontent.com/wiki/pgriziotti/company-communicator-reloaded/images/company-communicator-reloaded-compose.png)

> **This fork (`pgriziotti/company-communicator-reloaded`)** picks up Company Communicator from [Cristiano Gomes' community fork](https://github.com/cristianoag/microsoft-teams-apps-company-communicator) (v5.31) and carries it onto a fully modernized, currently-supported Azure/.NET foundation — **.NET 8, Azure Functions isolated worker model, Managed Identity-first storage/Service Bus access, Graph SDK v5, Bot Builder 4.22.9, TeamsJS v2** — plus roughly 20 concrete bug fixes found along the way. Full technical changelog: **[What changed in 6.0](https://github.com/pgriziotti/company-communicator-reloaded/wiki/What-changed-in-6.0)**.

> ⚠️ **Breaking change in 6.0 — single-tenant requirement.** Every Azure AD app registration this app uses must now be single-tenant, with matching single-tenant Bot Service resources (Azure Bot Service no longer supports creating multitenant bots). Most installations need zero changes to upgrade; a few specific setups (existing multitenant app registrations, or an Azure subscription in a different tenant than your Microsoft 365 tenant) need a documented pre-deployment step. **Read [Single-tenant requirement](https://github.com/pgriziotti/company-communicator-reloaded/wiki/Single-tenant-requirement) before deploying or upgrading.**

> ## 🚀 Have an older Company Communicator installation? There's a tested upgrade path.
>
> This fork has a **documented, end-to-end tested procedure** for migrating an existing installation (any older .NET Core 3.1/.NET 6 version, from the original Microsoft template or from Cristiano's community fork) onto this 6.0 codebase — in place, same tenant, with your message history and Teams app installations preserved. See **[Manual in-place migration to 6.0](https://github.com/pgriziotti/company-communicator-reloaded/wiki/Manual-migration-to-6.0)**.
>
> **Want help doing it, step by step, together?** Email **[CCReloaded@outlook.com](mailto:CCReloaded@outlook.com)** — I'll get back to you ASAP.

## Key features

* **Message creation:** Easily create messages by using a team tab where team members who are permissioned can collaborate and create messages.
* **Audience selection:** Pick from five options to target audience. Send to general channel of selected teams, send in 1:1 chat to members of selected teams, send to all users who have the app installed, send to M365 groups, distribution lists or security groups, or send to a list of users uploaded from a text/CSV file.
* **Selective feature flags (new in 6.0):** Administrators can independently disable any of the five audience-targeting options or the delivery-report export per deployment, with everything enabled by default for full backward compatibility. See [New features in 6.0](https://github.com/pgriziotti/company-communicator-reloaded/wiki/New-features-in-6.0).
* **Message metrics:** Export messages delivery report, including read status, button-click tracking, and reactions.
* **Localization:** Supports multiple locales, including Italian (added in 6.0).
* **Feedback:** Submit your feedback to the product team.

See the full breakdown in **[Key features](https://github.com/pgriziotti/company-communicator-reloaded/wiki/Key-features)**.

## Get started

Begin with the [Solution overview](https://github.com/pgriziotti/company-communicator-reloaded/wiki/Solution-overview) to read about what the app does and how it works.

When you're ready to try out Company Communicator, or to use it in your own organization, you can choose to follow one of the below guides.
* [Deployment guide](https://github.com/pgriziotti/company-communicator-reloaded/wiki/Deployment-guide).
    * **Recommended.** Manual, step-by-step ARM deployment — full control over every step, validated end-to-end for both fresh installs and in-place migrations (see [Manual in-place migration to 6.0](https://github.com/pgriziotti/company-communicator-reloaded/wiki/Manual-migration-to-6.0)), including the cross-tenant scenario `deploy.ps1` can't automate (see [Single-tenant requirement](https://github.com/pgriziotti/company-communicator-reloaded/wiki/Single-tenant-requirement)).
* [Deployment guide powershell](https://github.com/pgriziotti/company-communicator-reloaded/wiki/Deployment-guide-powershell).
    * The entire set-up is automated by the PowerShell script, including in-place upgrades of an existing installation (`-isUpgrade`, not yet validated against a genuinely independent old environment — see [Upgrading from an older version](https://github.com/pgriziotti/company-communicator-reloaded/wiki/Upgrade-path)).
* [Deployment guide certificate](https://github.com/pgriziotti/company-communicator-reloaded/wiki/Deployment-guide-certificate).
    * Manual deployment option with certificates. ⚠️ Untested end-to-end in this fork's 6.0 modernization — community validation/feedback welcome (the other two guides above have both been tested live).

## Upgrading from an older version

If you have an existing Company Communicator installation on the older .NET 6/in-process stack, see **[Upgrading from an older version](https://github.com/pgriziotti/company-communicator-reloaded/wiki/Upgrade-path)**. The concrete, tested migration path is the **[manual ARM deployment procedure](https://github.com/pgriziotti/company-communicator-reloaded/wiki/Manual-migration-to-6.0)** — it's been run end-to-end (same resource group, same storage account/Key Vault preserved, app registrations reused with rotated secrets) and confirmed working, including message history and Teams app continuity. It does **not** use `deploy.ps1 -isUpgrade`.

Prefer to walk through it with someone rather than go it alone? Email **[CCReloaded@outlook.com](mailto:CCReloaded@outlook.com)** and we can do it together, step by step — I'll respond ASAP.

## Feedback

Have a question, idea, or just want to share how you're using this? Start a [discussion](https://github.com/pgriziotti/company-communicator-reloaded/discussions).

Found a bug or have a concrete feature request? Open an [issue](https://github.com/pgriziotti/company-communicator-reloaded/issues/new).

## Legal notice

This app template is provided under the [MIT License](https://github.com/OfficeDev/microsoft-teams-company-communicator-app/blob/main/LICENSE) terms.  In addition to these terms, by using this app template you agree to the following:

- You, not Microsoft, will license the use of your app to users or organization. 

- This app template is not intended to substitute your own regulatory due diligence or make you or your app compliant with respect to any applicable regulations, including but not limited to privacy, healthcare, employment, or financial regulations.

- You are responsible for complying with all applicable privacy and security regulations including those related to use, collection and handling of any personal data by your app. This includes complying with all internal privacy and security policies of your organization if your app is developed to be sideloaded internally within your organization. Where applicable, you may be responsible for data related incidents or data subject requests for data collected through your app.

- Any trademarks or registered trademarks of Microsoft in the United States and/or other countries and logos included in this repository are the property of Microsoft, and the license for this project does not grant you rights to use any Microsoft names, logos or trademarks outside of this repository. Microsoft’s general trademark guidelines can be found [here](https://www.microsoft.com/en-us/legal/intellectualproperty/trademarks/usage/general.aspx).

- If the app template enables access to any Microsoft Internet-based services (e.g., Office365), use of those services will be subject to the separately-provided terms of use. In such cases, Microsoft may collect telemetry data related to app template usage and operation. Use and handling of telemetry data will be performed in accordance with such terms of use.

- Use of this template does not guarantee acceptance of your app to the Teams app store. To make this app available in the Teams app store, you will have to comply with the [submission and validation process](https://docs.microsoft.com/en-us/microsoftteams/platform/concepts/deploy-and-publish/appsource/publish), and all associated requirements such as including your own privacy statement and terms of use for your app.

## Contributing

This project welcomes contributions and suggestions.  Most contributions require you to agree to a
Contributor License Agreement (CLA) declaring that you have the right to, and actually do, grant us
the rights to use your contribution. For details, visit https://cla.microsoft.com.

When you submit a pull request, a CLA-bot will automatically determine whether you need to provide
a CLA and decorate the PR appropriately (e.g., label, comment). Simply follow the instructions
provided by the bot. You will only need to do this once across all repos using our CLA.

This project has adopted the [Microsoft Open Source Code of Conduct](https://opensource.microsoft.com/codeofconduct/).
For more information see the [Code of Conduct FAQ](https://opensource.microsoft.com/codeofconduct/faq/) or
contact [opencode@microsoft.com](mailto:opencode@microsoft.com) with any additional questions or comments.

## Community Fork Changes

This is the log of changes implemented for Company Communicator.

> **6.0** — full modernization release (.NET 8, Azure Functions isolated worker, Managed Identity, Graph SDK v5, Bot Builder 4.22.9, TeamsJS v2) plus ~20 bug fixes. Full detail: [What changed in 6.0](https://github.com/pgriziotti/company-communicator-reloaded/wiki/What-changed-in-6.0). Everything below is the inherited community-fork history up to v5.31.

**v5.31** 
  - Merge official version over

**v5.13**
  - Reactions to messages sent by the bot are now tracked to the database. Reports can be created using Power BI connected directly to the Azure Storage Account or the CSV file with the information can be exported to be analized on Excel. 
  - The CSV report exported by authors now includes information on Reactions.

**v5.12**
  - The CSV report exported by authors now includes information on ReadStatus and ButtonTracking. That will make easier for author to create simple reports without Power BI or accessing directly the database. 

**v5.11**
  - ATTENTION!!! - Merge of v5.1. If you have a deployment based on v4.XX you need to follow instructions [v5 migration guide](https://github.com/cristianoag/microsoft-teams-apps-company-communicator/wiki/v5-migration-guide) to update your setup.
  - Inclusion of the MasterAdminUpns and TargetingEnabled variables to the deployment template, those variables will be available during setup moving forward.

**v4.51**
- Fix for the fsevents issue
- Fix for the image expansion control when cards with buttons are created

**v4.5**
- Merge of PR to implement select/unselect buttons to control the inclusion of multiple Teams that are enabled for posting messages by setting-up the user bot.

**v4.45**
- Button urls with multiple parameters on the querystring were being stripped out when clicking on the buttons by the button tracking mechanism. Changed the code to encode the URL when sending the card and decoding it just before redirect inside the tracking code.
- Fix for the issue that was opening blank pages when clicking buttons during the message preview.

**v4.44**
- When uploading a CSV file and then a second one to replace the first, the upload box was staying in error state. Fix the error handling when uploading CSV files to allow uploading CSV files multiple times to replace previous versions. Cause by the changes on the way we account the image file size vs the card size. 

**v4.43**
- Fix to trail spaces after separators (, or ;) when specifying multiple masteradminupns in the app service configuration variable
- When upload blob storage is enabled, the size of the image was being accounted and blocking the upload of CSV files due to size restrictions. Now when enabling blob storage upload for images, the size of the image is not being discounted from the card size. That allows upload of CSV files up to the limit of the card (~30k).

**v4.42**
- Change to allow expansion of images in adaptive cards as described in https://devblogs.microsoft.com/microsoft365dev/five-new-features-enhancing-adaptive-cards-in-microsoft-teams/. This is to allow users better read content in high resolution images.
- Update to the CSV upload function to deal with files generated by excel (single column CSV files with tab delimiters instead of commas). CSV parser now validates files with tab or comma separators.

**v4.41**
- Fix to ensure the azure functions are using the right version of MSBuild. Avoid errors when compiling the code during sync process due to updates made to the AdaptiveCard library.

**v4.40**
- Implemented the App Service config variable DisableReadTracking to disable message read tracking. That is because we have some customers that installed CC in a S1/Small instance and that config doesn't support the additional load imposed by the read tracking mechanism.
- The read tracking code is now inside a try/catch to reduce the risk of crashing the App Service in resource depletion situations caused by running CC in S1/small App Service plans.
- https://tech-peanuts.com/2022/04/06/company-communicator-in-s1-small-app-service-plans/

**v4.32**
- Fixed a bug with URL encoding in mobile devices where button with names containing spaces were not working as expected.
- Customized the alert shown when messare are sent to have a localized message. Instead of the default sent card we now have custom messages in all supported languages.

**v4.31**
- Fixed bug for msg without buttons

**v4.30**
- Message tracking has been extended to include message button click tracking. 
- Updating the PBIX file to report on button click tracking.

**v4.23**
- Fix when deleting group associations. Due to the changes incorporated to support multiple associations for a specific groups the code to delete group associations was not working.

**v4.22**
- Fix for the error when saving messages with the targeting mode enabled.
- Fix for the radiobutton selection issue when targeting mode is enabled. Now authors in targeting mode will get the groups radion item selected by default.

**v4.21**
- Change to allow the selection of the same group in multiple instances of the authors app with targeting mode enabled.
