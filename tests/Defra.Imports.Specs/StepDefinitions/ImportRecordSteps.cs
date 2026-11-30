namespace Defra.Imports.Specs.StepDefinitions
{
    using System.Threading.Tasks;
    using Defra.Imports.Model;
    using Defra.Imports.Specs.Services;
    using Microsoft.Xrm.Sdk;
    using PowerPlaywright.Framework.Pages;
    using Reqnroll;

    /// <summary>
    /// Steps relating to Import Records.
    /// </summary>
    [Binding]
    public class ImportRecordSteps
    {
        private readonly ImportRecordScenarioService importRecordScenarioService;
        private readonly PowerPlaywrightContext powerPlaywrightCtx;
        private readonly RecordNavigatorService recordNavigator;

        /// <summary>
        /// Initializes a new instance of the <see cref="ImportRecordSteps"/> class.
        /// </summary>
        /// <param name="importRecordScenarioService">The Import Record scenario service.</param>
        /// <param name="powerPlaywrightCtx">The PowerPlaywright context.</param>
        /// <param name="recordNavigator">The record navigator service.</param>
        public ImportRecordSteps(ImportRecordScenarioService importRecordScenarioService, PowerPlaywrightContext powerPlaywrightCtx, RecordNavigatorService recordNavigator)
        {
            this.importRecordScenarioService = importRecordScenarioService;
            this.powerPlaywrightCtx = powerPlaywrightCtx;
            this.recordNavigator = recordNavigator;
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

            this.powerPlaywrightCtx.ActivePage = await this.recordNavigator.NavigateToRecordAsync(
                new EntityReference(defraimp_importapplication.EntityLogicalName, scenario.CaseworkerCreatesImportRecordFromNotificationEvent.ImportRecordId));
        }
    }
}
