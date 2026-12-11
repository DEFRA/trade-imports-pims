namespace Defra.Imports.Specs.StepDefinitions
{
    using System.Threading.Tasks;
    using Defra.Imports.Model;
    using Defra.Imports.Scenarios;
    using Defra.Imports.Specs.Services;
    using Microsoft.Xrm.Sdk;
    using Reqnroll;

    /// <summary>
    /// Steps relating to Post Import Checks.
    /// </summary>
    [Binding]
    public class PostImportCheckSteps
    {
        private readonly ServiceClientFactory clientFactory;
        private readonly ImportRecordScenarioService importRecordScenarioService;
        private readonly PowerPlaywrightContext powerPlaywrightCtx;
        private readonly RecordNavigatorService recordNavigator;

        /// <summary>
        /// Initializes a new instance of the <see cref="PostImportCheckSteps"/> class.
        /// </summary>
        /// <param name="clientFactory">The client factory.</param>
        /// <param name="importRecordScenarioService">The Import Record scenario service.</param>
        /// <param name="powerPlaywrightCtx">The PowerPlaywright context.</param>
        /// <param name="recordNavigator">The record navigator service.</param>
        public PostImportCheckSteps(ServiceClientFactory clientFactory, ImportRecordScenarioService importRecordScenarioService, PowerPlaywrightContext powerPlaywrightCtx, RecordNavigatorService recordNavigator)
        {
            this.clientFactory = clientFactory;
            this.importRecordScenarioService = importRecordScenarioService;
            this.powerPlaywrightCtx = powerPlaywrightCtx;
            this.recordNavigator = recordNavigator;
        }

        /// <summary>
        /// Creates a Post Import Check for an Importer Notification that has a related Import Record, and navigates to it.
        /// </summary>
        /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
        [Given("I have opened a 'Post Import Check' for an Importer Notification with related Import Records")]
        public async Task GivenIHaveOpenedAPostImportCheckForAnImporterNotificationWithRelatedImportRecords()
        {
            this.powerPlaywrightCtx.Validate();

            var scenario = await this.importRecordScenarioService.GetOrCreateAsync();
            var importerNotificationId = scenario.CaseworkerCreatesImportRecordFromNotificationEvent.ImporterNotificationId;

            // The related Import Record is deliberately left empty so that the lookup can be opened and its results asserted.
            var postImportCheck = new Entity(defraimp_importinspection.EntityLogicalName);
            postImportCheck["defraimp_relatedimporternotification"] = new EntityReference(defraimp_ImporterNotification.EntityLogicalName, importerNotificationId);

            using (var client = this.clientFactory.GetClient(this.powerPlaywrightCtx.ActiveUserId))
            {
                postImportCheck.Id = await client.CreateAsync(postImportCheck);
            }

            this.powerPlaywrightCtx.ActivePage = await this.recordNavigator.NavigateToRecordAsync(postImportCheck.ToEntityReference());
        }
    }
}
