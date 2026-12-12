namespace Defra.Imports.Workflows.ImportApplication
{
    using System;
    using System.Activities;
    using Defra.Imports.Application.FieldMapping;
    using Defra.Imports.Infrastructure.Workflows;

    /// <summary>
    /// Adapts the arguments of the <see cref="MapFieldsFromNotificationToImportRecord"/> activity to the
    /// <see cref="IRecordFieldMapper"/>. Any failure is not caught, as the legacy activity did not catch it.
    /// </summary>
    public sealed class MapFieldsFromNotificationToImportRecordHandler : IWorkflowActivityHandler
    {
        private readonly MapFieldsFromNotificationToImportRecord activity;
        private readonly CodeActivityContext context;
        private readonly IRecordFieldMapper fieldMapper;

        /// <summary>Initializes a new instance of the <see cref="MapFieldsFromNotificationToImportRecordHandler"/> class.</summary>
        /// <param name="activity">The exact host-created activity instance for this invocation.</param>
        /// <param name="context">The current workflow execution context.</param>
        /// <param name="fieldMapper">The service that copies the fields.</param>
        public MapFieldsFromNotificationToImportRecordHandler(
            MapFieldsFromNotificationToImportRecord activity,
            CodeActivityContext context,
            IRecordFieldMapper fieldMapper)
        {
            this.activity = activity ?? throw new ArgumentNullException(nameof(activity));
            this.context = context ?? throw new ArgumentNullException(nameof(context));
            this.fieldMapper = fieldMapper ?? throw new ArgumentNullException(nameof(fieldMapper));
        }

        /// <inheritdoc/>
        public void Execute()
        {
            // The legacy activity checked its arguments in this order, so the first missing one is the one named.
            var source = FieldMappingArguments.Require(this.activity.NotificationToMapFrom.Get(this.context), nameof(this.activity.NotificationToMapFrom));
            var target = FieldMappingArguments.Require(this.activity.ImportRecordToMapTo.Get(this.context), nameof(this.activity.ImportRecordToMapTo));
            var mappingWebResource = FieldMappingArguments.Require(this.activity.FieldMappingResource.Get(this.context), nameof(this.activity.FieldMappingResource));
            var overwriteExisting = this.activity.OverwriteExistingFields.Get(this.context);

            this.fieldMapper.MapUsingWebResource(source, target, mappingWebResource, overwriteExisting);
        }
    }
}
