namespace Defra.Imports.Workflows.ImportApplication
{
    using System.Activities;
    using Defra.Imports.Infrastructure.Workflows;
    using Microsoft.Xrm.Sdk;
    using Microsoft.Xrm.Sdk.Workflow;

    /// <summary>
    /// Replaces the countries of transit of an import record with those of an importer notification. The class name,
    /// the activity registration and the arguments are retained; <see cref="PopulateCountriesOfTransitFromNotificationHandler"/>
    /// adapts the arguments and calls the application service.
    /// </summary>
    public sealed class PopulateCountriesOfTransitFromNotification : WorkflowActivityBase<PopulateCountriesOfTransitFromNotificationHandler>
    {
        /// <summary>Initializes a new instance of the <see cref="PopulateCountriesOfTransitFromNotification"/> class.</summary>
        public PopulateCountriesOfTransitFromNotification()
            : base(WorkflowCompositionRoot.Root)
        {
        }

        /// <summary>Gets or sets the importer notification to take the countries of transit from.</summary>
        [Input("Importer Notification to populate transit countries from")]
        [RequiredArgument]
        [ReferenceTarget("defraimp_importernotification")]
        public InArgument<EntityReference> Notification { get; set; }

        /// <summary>Gets or sets the import record to give the countries of transit to.</summary>
        [Input("Importer Record to populate transit countries to")]
        [RequiredArgument]
        [ReferenceTarget("defraimp_importapplication")]
        public InArgument<EntityReference> ImportRecord { get; set; }
    }
}
