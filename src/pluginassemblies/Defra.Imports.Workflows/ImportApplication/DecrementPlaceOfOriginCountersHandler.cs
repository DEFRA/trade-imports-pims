namespace Defra.Imports.Workflows.ImportApplication
{
    using System;
    using System.Activities;
    using Defra.Imports.Application.PlaceOfOrigin;
    using Defra.Imports.Infrastructure.Workflows;

    /// <summary>
    /// Adapts the import application argument of the <see cref="DecrementPlaceOfOriginCounters"/> activity to the
    /// <see cref="IPlaceOfOriginCounterDecrementer"/>. Any failure is not caught, as the legacy activity did not catch
    /// it.
    /// </summary>
    public sealed class DecrementPlaceOfOriginCountersHandler : IWorkflowActivityHandler
    {
        private readonly DecrementPlaceOfOriginCounters activity;
        private readonly CodeActivityContext context;
        private readonly IPlaceOfOriginCounterDecrementer decrementer;

        /// <summary>Initializes a new instance of the <see cref="DecrementPlaceOfOriginCountersHandler"/> class.</summary>
        /// <param name="activity">The exact host-created activity instance for this invocation.</param>
        /// <param name="context">The current workflow execution context.</param>
        /// <param name="decrementer">The place of origin counter decrementer.</param>
        public DecrementPlaceOfOriginCountersHandler(
            DecrementPlaceOfOriginCounters activity,
            CodeActivityContext context,
            IPlaceOfOriginCounterDecrementer decrementer)
        {
            this.activity = activity ?? throw new ArgumentNullException(nameof(activity));
            this.context = context ?? throw new ArgumentNullException(nameof(context));
            this.decrementer = decrementer ?? throw new ArgumentNullException(nameof(decrementer));
        }

        /// <inheritdoc/>
        public void Execute()
        {
            this.decrementer.Decrement(this.activity.ImportApplication.Get(this.context).Id);
        }
    }
}
