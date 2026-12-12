namespace Defra.Imports.Workflows.Autonumber
{
    using System;
    using System.Activities;
    using Defra.Imports.Application.InspectionRequirements;
    using Defra.Imports.Infrastructure.Logging;
    using Defra.Imports.Infrastructure.Workflows;
    using Microsoft.Xrm.Sdk;

    /// <summary>
    /// Adapts the counter name argument of the <see cref="DecrementAutonumber"/> activity to
    /// <see cref="AutonumberCounters"/>. A plug-in exception is traced and swallowed, as the legacy activity did;
    /// any other failure is not caught.
    /// </summary>
    public sealed class DecrementAutonumberHandler : IWorkflowActivityHandler
    {
        private readonly DecrementAutonumber activity;
        private readonly CodeActivityContext context;
        private readonly AutonumberCounters counters;
        private readonly ILogWriter logWriter;

        /// <summary>Initializes a new instance of the <see cref="DecrementAutonumberHandler"/> class.</summary>
        /// <param name="activity">The exact host-created activity instance for this invocation.</param>
        /// <param name="context">The current workflow execution context.</param>
        /// <param name="counters">The shared autonumber counters.</param>
        /// <param name="logWriter">The writer for the invocation's trace.</param>
        public DecrementAutonumberHandler(
            DecrementAutonumber activity,
            CodeActivityContext context,
            AutonumberCounters counters,
            ILogWriter logWriter)
        {
            this.activity = activity ?? throw new ArgumentNullException(nameof(activity));
            this.context = context ?? throw new ArgumentNullException(nameof(context));
            this.counters = counters ?? throw new ArgumentNullException(nameof(counters));
            this.logWriter = logWriter ?? throw new ArgumentNullException(nameof(logWriter));
        }

        /// <inheritdoc/>
        public void Execute()
        {
            try
            {
                var counterName = this.activity.AutonumberCounterName.Get(this.context);

                // For later investigation, preserved from the legacy activity: the autonumber is read and then
                // updated unconditionally, a missing autonumber fails with a null reference, and the read is neither
                // ordered nor limited, so a duplicated key resolves arbitrarily.
                this.counters.Decrement(counterName);
            }
            catch (InvalidPluginExecutionException exception)
            {
                // For later investigation, preserved from the legacy activity: the message is traced under the name
                // of the increment activity, not of this one.
                this.logWriter.Log(Severity.Error, nameof(IncrementAutonumber), exception.Message);
            }
        }
    }
}
