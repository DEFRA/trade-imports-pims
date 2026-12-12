namespace Defra.Imports.Workflows.MatchRecord
{
    using System;
    using System.Activities;
    using Defra.Imports.Application.FieldMapping;
    using Defra.Imports.Infrastructure.Workflows;

    /// <summary>
    /// Adapts the arguments of the <see cref="PopulateImportRecordFromImporterNotification"/> activity to the
    /// <see cref="IImportRecordPopulator"/>. Any failure is not caught, as the legacy activity did not catch it.
    /// </summary>
    public sealed class PopulateImportRecordFromImporterNotificationHandler : IWorkflowActivityHandler
    {
        private readonly PopulateImportRecordFromImporterNotification activity;
        private readonly CodeActivityContext context;
        private readonly IImportRecordPopulator populator;

        /// <summary>Initializes a new instance of the <see cref="PopulateImportRecordFromImporterNotificationHandler"/> class.</summary>
        /// <param name="activity">The exact host-created activity instance for this invocation.</param>
        /// <param name="context">The current workflow execution context.</param>
        /// <param name="populator">The service that copies the fields.</param>
        public PopulateImportRecordFromImporterNotificationHandler(
            PopulateImportRecordFromImporterNotification activity,
            CodeActivityContext context,
            IImportRecordPopulator populator)
        {
            this.activity = activity ?? throw new ArgumentNullException(nameof(activity));
            this.context = context ?? throw new ArgumentNullException(nameof(context));
            this.populator = populator ?? throw new ArgumentNullException(nameof(populator));
        }

        /// <inheritdoc/>
        public void Execute()
        {
            // The legacy activity checked its arguments in this order, so the first missing one is the one named.
            var source = FieldMappingArguments.Require(this.activity.ImporterNotificationToMapFrom.Get(this.context), nameof(this.activity.ImporterNotificationToMapFrom));
            var target = FieldMappingArguments.Require(this.activity.ImportRecordToMapTo.Get(this.context), nameof(this.activity.ImportRecordToMapTo));
            var overwriteExisting = this.activity.OverwriteExistingFields.Get(this.context);

            // Suspected defect, preserved from the legacy activity: a missing match record is reported as a missing
            // importer notification, because the check names the wrong argument. It is the fourth argument checked, as
            // it was.
            var matchRecord = FieldMappingArguments.Require(this.activity.MatchRecord.Get(this.context), nameof(this.activity.ImporterNotificationToMapFrom));
            var mappingWebResource = FieldMappingArguments.Require(this.activity.FieldMappingResource.Get(this.context), nameof(this.activity.FieldMappingResource));

            this.populator.PopulateFromImporterNotification(matchRecord, source, target, mappingWebResource, overwriteExisting);
        }
    }
}
