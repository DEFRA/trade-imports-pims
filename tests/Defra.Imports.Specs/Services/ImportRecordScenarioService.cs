namespace Defra.Imports.Specs.Services
{
    using System.Threading.Tasks;
    using Defra.Imports.Scenarios;
    using Microsoft.Extensions.Logging;
    using Reqnroll;

    /// <summary>
    /// Provides the Import Record created for the current test scenario, creating it on first use so that
    /// steps which need one share the same record.
    /// </summary>
    public class ImportRecordScenarioService
    {
        private readonly ServiceClientFactory clientFactory;
        private readonly ILoggerProvider loggerProvider;
        private readonly ScenarioContext ctx;
        private readonly PowerPlaywrightContext powerPlaywrightCtx;

        /// <summary>
        /// Initializes a new instance of the <see cref="ImportRecordScenarioService"/> class.
        /// </summary>
        /// <param name="clientFactory">The client factory.</param>
        /// <param name="loggerProvider">The logger provider.</param>
        /// <param name="ctx">The scenario context.</param>
        /// <param name="powerPlaywrightCtx">The PowerPlaywright context.</param>
        public ImportRecordScenarioService(ServiceClientFactory clientFactory, ILoggerProvider loggerProvider, ScenarioContext ctx, PowerPlaywrightContext powerPlaywrightCtx)
        {
            this.clientFactory = clientFactory;
            this.loggerProvider = loggerProvider;
            this.ctx = ctx;
            this.powerPlaywrightCtx = powerPlaywrightCtx;
        }

        /// <summary>
        /// Gets the Import Record scenario already built for this test scenario, or builds and stores one.
        /// </summary>
        /// <returns>The Import Record scenario.</returns>
        public async Task<ImportRecordScenario> GetOrCreateAsync()
        {
            if (this.ctx.TryGetValue<ImportRecordScenario>(out var scenario))
            {
                return scenario;
            }

            scenario = await new ImportRecordScenario.Builder(
                    this.clientFactory,
                    this.loggerProvider,
                    new ScenarioEnvironmentContext(this.powerPlaywrightCtx.UserContext))
                .NotificationSubmittedByLogicApp()
                .CreatedByCaseworker()
                .BuildAsync();

            this.ctx.Set(scenario);

            return scenario;
        }
    }
}
