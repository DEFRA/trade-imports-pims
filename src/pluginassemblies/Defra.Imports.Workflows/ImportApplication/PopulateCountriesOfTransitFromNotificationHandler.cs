namespace Defra.Imports.Workflows.ImportApplication
{
    using System;
    using System.Activities;
    using Defra.Imports.Application.CountriesOfTransit;
    using Defra.Imports.Infrastructure.Workflows;

    /// <summary>
    /// Adapts the arguments of the <see cref="PopulateCountriesOfTransitFromNotification"/> activity to the
    /// <see cref="IImportRecordCountriesOfTransitPopulator"/>. Any failure is not caught, as the legacy activity did
    /// not catch it.
    /// </summary>
    public sealed class PopulateCountriesOfTransitFromNotificationHandler : IWorkflowActivityHandler
    {
        private readonly PopulateCountriesOfTransitFromNotification activity;
        private readonly CodeActivityContext context;
        private readonly IImportRecordCountriesOfTransitPopulator populator;

        /// <summary>Initializes a new instance of the <see cref="PopulateCountriesOfTransitFromNotificationHandler"/> class.</summary>
        /// <param name="activity">The exact host-created activity instance for this invocation.</param>
        /// <param name="context">The current workflow execution context.</param>
        /// <param name="populator">The service that replaces the countries of transit of the import record.</param>
        public PopulateCountriesOfTransitFromNotificationHandler(
            PopulateCountriesOfTransitFromNotification activity,
            CodeActivityContext context,
            IImportRecordCountriesOfTransitPopulator populator)
        {
            this.activity = activity ?? throw new ArgumentNullException(nameof(activity));
            this.context = context ?? throw new ArgumentNullException(nameof(context));
            this.populator = populator ?? throw new ArgumentNullException(nameof(populator));
        }

        /// <inheritdoc/>
        public void Execute()
        {
            // The legacy activity checked its arguments in this order, so the first missing one is the one named.
            var notification = this.activity.Notification.Get(this.context)
                ?? throw new ArgumentNullException(nameof(this.activity.Notification));
            var importRecord = this.activity.ImportRecord.Get(this.context)
                ?? throw new ArgumentNullException(nameof(this.activity.ImportRecord));

            this.populator.PopulateFromNotification(notification, importRecord);
        }
    }
}
