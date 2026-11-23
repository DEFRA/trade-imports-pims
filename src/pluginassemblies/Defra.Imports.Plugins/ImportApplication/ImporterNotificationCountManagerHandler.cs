namespace Defra.Imports.Plugins.ImportApplication
{
    using System;
    using Defra.Imports.Application.PlaceOfOrigin;
    using Defra.Imports.Infrastructure.Plugins;

    /// <summary>
    /// Adapts the post-operation, synchronous Create, Update and Delete steps of defraimp_importapplication to the
    /// <see cref="IPrimaryImporterNotificationCounter"/>. A step that does not match the registration contract fails.
    /// Only the outermost execution (depth 1) is counted, and any failure is not caught, as the legacy plug-in did not
    /// catch it.
    /// </summary>
    public sealed class ImporterNotificationCountManagerHandler : IPluginHandler
    {
        private readonly IPrimaryImporterNotificationCounter counter;
        private readonly IPluginExecution execution;

        /// <summary>Initializes a new instance of the <see cref="ImporterNotificationCountManagerHandler"/> class.</summary>
        /// <param name="counter">The primary importer notification counter.</param>
        /// <param name="execution">The current invocation's services.</param>
        public ImporterNotificationCountManagerHandler(IPrimaryImporterNotificationCounter counter, IPluginExecution execution)
        {
            this.counter = counter ?? throw new ArgumentNullException(nameof(counter));
            this.execution = execution ?? throw new ArgumentNullException(nameof(execution));
        }

        /// <inheritdoc/>
        public void Execute()
        {
            var context = this.execution.Context;
            PlaceOfOriginCounterStep.ValidateCreateUpdateOrDelete(context);

            // A step that another plug-in or workflow triggered is not counted again.
            if (context.Depth != 1)
            {
                return;
            }

            this.counter.Count(PlaceOfOriginCounterStep.Before(context), PlaceOfOriginCounterStep.After(context));
        }
    }
}
