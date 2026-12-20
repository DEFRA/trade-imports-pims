namespace Defra.Imports.Specs.StepDefinitions
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading.Tasks;
    using Defra.Imports.Model;
    using Defra.Imports.Scenarios;
    using Defra.Imports.Scenarios.Extensions;
    using Defra.Imports.Specs.Services;
    using FluentAssertions;
    using FluentAssertions.Execution;
    using Microsoft.Extensions.Logging;
    using Microsoft.Xrm.Sdk;
    using Microsoft.Xrm.Sdk.Query;
    using PowerPlaywright.Framework.Pages;
    using Reqnroll;

    /// <summary>
    /// Steps relating to Import Records.
    /// </summary>
    [Binding]
    public class ImportRecordSteps
    {
        private static readonly IReadOnlyDictionary<string, Tuple<string, string>> CopiedFields = new Dictionary<string, Tuple<string, string>>
        {
            ["Devolved Office"] = Tuple.Create("defraimp_devolvedofficeid", "defraimp_devolvedoffice"),
            ["Commodity Code"] = Tuple.Create("defraimp_commoditycode", "defraimp_commodityid"),
            ["Purpose of Movement"] = Tuple.Create("defraimp_animalcertifiedas", "defraimp_commoditiesanimalscertifiedas"),
            ["Country of Origin"] = Tuple.Create("defraimp_countryoforiginid", "defraimp_countryoforiginid"),
            ["Point of Entry"] = Tuple.Create("defraimp_pointofentry", "defraimp_portofentry"),
            ["Imp Type"] = Tuple.Create("defraimp_imptypeid", "defraimp_imptypeid"),
            ["Quantity"] = Tuple.Create("defraimp_quantity", "defraimp_commoditiesnumberofanimals"),
            ["IPAFFS Species ID"] = Tuple.Create("defraimp_ipaffsspeciesid", "defraimp_commodityspeciesid"),
            ["Transporter Type"] = Tuple.Create("defraimp_transportertype", "defraimp_transportertype"),
        };

        private readonly ImportRecordScenarioService importRecordScenarioService;
        private readonly ServiceClientFactory clientFactory;
        private readonly ILoggerProvider loggerProvider;
        private readonly PowerPlaywrightContext powerPlaywrightCtx;
        private readonly RecordNavigatorService recordNavigator;
        private readonly ScenarioContext ctx;

        /// <summary>
        /// Initializes a new instance of the <see cref="ImportRecordSteps"/> class.
        /// </summary>
        /// <param name="importRecordScenarioService">The Import Record scenario service.</param>
        /// <param name="clientFactory">The client factory.</param>
        /// <param name="loggerProvider">The logger provider.</param>
        /// <param name="powerPlaywrightCtx">The PowerPlaywright context.</param>
        /// <param name="recordNavigator">The record navigator service.</param>
        /// <param name="ctx">The scenario context.</param>
        public ImportRecordSteps(ImportRecordScenarioService importRecordScenarioService, ServiceClientFactory clientFactory, ILoggerProvider loggerProvider, PowerPlaywrightContext powerPlaywrightCtx, RecordNavigatorService recordNavigator, ScenarioContext ctx)
        {
            this.importRecordScenarioService = importRecordScenarioService;
            this.clientFactory = clientFactory;
            this.loggerProvider = loggerProvider;
            this.powerPlaywrightCtx = powerPlaywrightCtx;
            this.recordNavigator = recordNavigator;
            this.ctx = ctx;
        }

        /// <summary>
        /// Submits an Importer Notification, has a caseworker create an Import Record from it, and navigates to the Import Record.
        /// </summary>
        /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
        [Given("I have opened an Import Record")]
        public async Task GivenIHaveOpenedAnImportRecord()
        {
            this.powerPlaywrightCtx.Validate();

            var scenario = await this.importRecordScenarioService.GetOrCreateAsync();

            await this.NavigateToImportRecordAsync(scenario.CaseworkerCreatesImportRecordFromNotificationEvent.ImportRecordId);
        }

        /// <summary>
        /// Finds and opens the Import Record created from the open Importer Notification.
        /// </summary>
        /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
        [When("I create an Import Record from the Importer Notification")]
        public async Task WhenICreateAnImportRecordFromTheImporterNotification()
        {
            this.powerPlaywrightCtx.ValidatePage<IEntityRecordPage>();

            var recordPage = (IEntityRecordPage)this.powerPlaywrightCtx.ActivePage;
            await recordPage.Form.CommandBar.ClickCommandAsync("Create Import Record From Notification");

            await this.WhenIOpenTheImportRecordCreatedFromTheImporterNotification();
        }

        /// <summary>
        /// Finds and opens the Import Record created from the open Importer Notification.
        /// </summary>
        /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
        [When("I open the Import Record created from the Importer Notification")]
        public async Task WhenIOpenTheImportRecordCreatedFromTheImporterNotification()
        {
            var scenario = this.ctx.Get<ImporterNotificationScenario>();
            var notificationId = scenario.LogicAppSubmitsImporterNotificationEvent.ImporterNotificationId;
            var importRecordId = await this.FindImportRecordCreatedForNotificationAsync(notificationId);

            this.ctx.Set(importRecordId, ScenarioContextKeys.ImportRecordId);
            await this.NavigateToImportRecordAsync(importRecordId);
        }

        /// <summary>
        /// Asserts that the Date Importer Notification Received matches the source submission date.
        /// </summary>
        /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
        [Then("the Date Importer Notification Received is the Importer Notification's Submission Date")]
        public async Task ThenTheDateImporterNotificationReceivedIsTheImporterNotificationsSubmissionDate()
        {
            var scenario = this.ctx.Get<ImporterNotificationScenario>();
            var expectedDate = scenario.LogicAppSubmitsImporterNotificationEvent.ImporterNotification.defraimp_submissiondate.Value.Date;

            await this.AssertCreatedImportRecordAsync(
                defraimp_importapplication.Fields.defraimp_DateIV66Received,
                importRecord =>
                {
                    DateTime? actualDate = importRecord.defraimp_DateIV66Received?.Date;
                    actualDate.Should().Be(expectedDate, "the Date Importer Notification Received should be the Importer Notification's Submission Date");
                });
        }

        /// <summary>
        /// Asserts that the created Import Record links to the source Importer Notification.
        /// </summary>
        /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
        [Then("the Primary Importer Notification is the Importer Notification")]
        public async Task ThenThePrimaryImporterNotificationIsTheImporterNotification()
        {
            var scenario = this.ctx.Get<ImporterNotificationScenario>();
            var expectedId = scenario.LogicAppSubmitsImporterNotificationEvent.ImporterNotificationId;

            await this.AssertCreatedImportRecordAsync(
                defraimp_importapplication.Fields.defraimp_PrimaryImporterNotificationId,
                importRecord =>
                {
                    Guid? actualId = importRecord.defraimp_PrimaryImporterNotificationId?.Id;
                    actualId.Should().Be(expectedId, "the Import Record should be linked to the Importer Notification it was created from");
                });
        }

        /// <summary>
        /// Asserts that the selected fields were copied from the source Importer Notification.
        /// </summary>
        /// <param name="table">The fields to compare.</param>
        /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
        [Then("the following fields are the same as the Importer Notification")]
        public async Task ThenTheFollowingFieldsAreTheSameAsTheImporterNotification(DataTable table)
        {
            var scenario = this.ctx.Get<ImporterNotificationScenario>();
            var fields = table.Rows.Select(r => r["Field"]).ToList();
            var mappings = fields.ToDictionary(f => f, f => CopiedFields[f]);
            using var client = this.clientFactory.GetAppUserClient();

            var notification = await client.RetrieveAsync(
                defraimp_ImporterNotification.EntityLogicalName,
                scenario.LogicAppSubmitsImporterNotificationEvent.ImporterNotificationId,
                new ColumnSet(mappings.Values.Select(m => m.Item2).ToArray()));

            await this.AssertCreatedImportRecordAsync(
                mappings.Values.Select(m => m.Item1).ToArray(),
                importRecord =>
                {
                    using (new AssertionScope())
                    {
                        foreach (var field in fields)
                        {
                            var actual = GetComparableValue(importRecord, mappings[field].Item1);
                            actual.Should().NotBeNull($"{field} should be populated");
                            actual.Should().Be(GetComparableValue(notification, mappings[field].Item2), $"{field} should be the same as the Importer Notification");
                        }
                    }
                });
        }

        /// <summary>
        /// Asserts that the selected related records match the source Importer Notification.
        /// </summary>
        /// <param name="table">The grids to compare.</param>
        /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
        [Then("the following related records are the same as the Importer Notification")]
        public async Task ThenTheFollowingRelatedRecordsAreTheSameAsTheImporterNotification(DataTable table)
        {
            var scenario = this.ctx.Get<ImporterNotificationScenario>();
            var notificationId = scenario.LogicAppSubmitsImporterNotificationEvent.ImporterNotificationId;
            if (!this.ctx.TryGetValue<Guid>(ScenarioContextKeys.ImportRecordId, out var importRecordId))
            {
                throw new InvalidOperationException("The Import Record created from the Importer Notification has not been opened.");
            }

            using var client = this.clientFactory.GetAppUserClient();

            using (new AssertionScope())
            {
                foreach (var grid in table.Rows.Select(r => r["Grid"]))
                {
                    var (importRecordSide, notificationSide) = grid switch
                    {
                        "Watch Flags" => (GetValues(client, "defraimp_watchflag", "defraimp_name", "defraimp_importapplicationid", importRecordId), GetValues(client, "defraimp_watchflag", "defraimp_name", "defraimp_importernotificationid", notificationId)),
                        "Countries of Transit" => (GetValues(client, "defraimp_importapplication_defra_country", "defra_countryid", "defraimp_importapplicationid", importRecordId), GetValues(client, "defraimp_importernotification_countriesoftransit", "defra_countryid", "defraimp_importernotificationid", notificationId)),
                        _ => throw new NotSupportedException($"The related records '{grid}' are not supported. Use Watch Flags or Countries of Transit."),
                    };

                    importRecordSide.Should().BeEquivalentTo(notificationSide, $"the {grid} should be the same as the Importer Notification's");
                }
            }
        }

        private static object GetComparableValue(Entity entity, string column)
        {
            var value = entity.Contains(column) ? entity[column] : null;

            return value switch
            {
                EntityReference reference => reference.Id,
                OptionSetValue optionSet => optionSet.Value,
                _ => value,
            };
        }

        private static List<string> GetValues(Microsoft.PowerPlatform.Dataverse.Client.ServiceClient client, string entityName, string column, string parentColumn, Guid parentId)
        {
            var query = new QueryExpression(entityName) { ColumnSet = new ColumnSet(column) };
            query.Criteria.AddCondition(parentColumn, ConditionOperator.Equal, parentId);

            return client.RetrieveMultiple(query).Entities.Select(e => GetComparableValue(e, column)?.ToString()).ToList();
        }

        private async Task<Guid> FindImportRecordCreatedForNotificationAsync(Guid notificationId)
        {
            Guid? importRecordId = null;
            using var client = this.clientFactory.GetAppUserClient();

            await RetryExtensions.RetryUntilSucceedsAsync(
                async () =>
                {
                    var query = new QueryExpression(defraimp_importapplication.EntityLogicalName)
                    {
                        ColumnSet = new ColumnSet(false),
                        TopCount = 1,
                    };
                    query.Criteria.AddCondition(
                        defraimp_importapplication.Fields.defraimp_PrimaryImporterNotificationId,
                        ConditionOperator.Equal,
                        notificationId);

                    var result = await client.RetrieveMultipleAsync(query).ConfigureAwait(false);
                    var importRecord = result.Entities.FirstOrDefault();

                    if (importRecord == null)
                    {
                        throw new InvalidOperationException($"No Import Record has been created for Importer Notification {notificationId} yet.");
                    }

                    importRecordId = importRecord.Id;
                },
                this.loggerProvider.CreateLogger(nameof(ImportRecordSteps)),
                retryCount: 5,
                delay: TimeSpan.FromSeconds(3));

            return importRecordId.Value;
        }

        private async Task AssertCreatedImportRecordAsync(string column, Action<defraimp_importapplication> assertion)
        {
            await this.AssertCreatedImportRecordAsync(new[] { column }, assertion);
        }

        private async Task AssertCreatedImportRecordAsync(string[] columns, Action<defraimp_importapplication> assertion)
        {
            if (!this.ctx.TryGetValue<Guid>(ScenarioContextKeys.ImportRecordId, out var importRecordId))
            {
                throw new InvalidOperationException("The Import Record created from the Importer Notification has not been opened.");
            }

            using var client = this.clientFactory.GetAppUserClient();

            await RetryExtensions.RetryUntilSucceedsAsync(
                async () =>
                {
                    var importRecord = (defraimp_importapplication)await client.RetrieveAsync(
                        defraimp_importapplication.EntityLogicalName,
                        importRecordId,
                        new ColumnSet(columns));

                    assertion(importRecord);
                },
                this.loggerProvider.CreateLogger(nameof(ImportRecordSteps)),
                retryCount: 5,
                delay: TimeSpan.FromSeconds(3));
        }

        private async Task NavigateToImportRecordAsync(Guid importRecordId)
        {
            this.powerPlaywrightCtx.ActivePage = await this.recordNavigator.NavigateToRecordAsync(
                new EntityReference(defraimp_importapplication.EntityLogicalName, importRecordId));
        }
    }
}
