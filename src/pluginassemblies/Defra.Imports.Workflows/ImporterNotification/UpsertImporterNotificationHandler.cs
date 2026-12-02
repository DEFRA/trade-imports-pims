namespace Defra.Imports.Workflows.ImporterNotification
{
    using System;
    using System.Activities;
    using Defra.Imports.Application.ImporterNotifications;
    using Defra.Imports.Infrastructure.Logging;
    using Defra.Imports.Infrastructure.Workflows;

    /// <summary>
    /// Adapts the arguments of the <see cref="UpsertImporterNotification"/> activity to the
    /// <see cref="IImporterNotificationUpserter"/> and reports the outcome through the activity's outputs. As the
    /// legacy activity did, it catches every failure and reports it as an error response, so that the workflow that
    /// runs the activity always receives a response.
    /// </summary>
    public sealed class UpsertImporterNotificationHandler : IWorkflowActivityHandler
    {
        private const string LogTag = "UpsertImporterNotification";

        private readonly UpsertImporterNotification activity;
        private readonly CodeActivityContext context;
        private readonly IImporterNotificationUpserter upserter;
        private readonly ILogWriter logWriter;

        /// <summary>Initializes a new instance of the <see cref="UpsertImporterNotificationHandler"/> class.</summary>
        /// <param name="activity">The exact host-created activity instance for this invocation.</param>
        /// <param name="context">The current workflow execution context.</param>
        /// <param name="upserter">The service that creates or updates the notification.</param>
        /// <param name="logWriter">The log writer.</param>
        public UpsertImporterNotificationHandler(
            UpsertImporterNotification activity,
            CodeActivityContext context,
            IImporterNotificationUpserter upserter,
            ILogWriter logWriter)
        {
            this.activity = activity ?? throw new ArgumentNullException(nameof(activity));
            this.context = context ?? throw new ArgumentNullException(nameof(context));
            this.upserter = upserter ?? throw new ArgumentNullException(nameof(upserter));
            this.logWriter = logWriter ?? throw new ArgumentNullException(nameof(logWriter));
        }

        /// <inheritdoc/>
        public void Execute()
        {
            try
            {
                var response = this.upserter.Upsert(this.activity.ASBMessage.Get(this.context));
                this.logWriter.Log(Severity.Info, LogTag, $"Response: {response.Succeeded}, Category: {response.Category}, Message: {response.Message}");
                this.activity.Response.Set(this.context, response.Succeeded);
                this.activity.Category.Set(this.context, response.Category);
                this.activity.Message.Set(this.context, response.Message);
            }
            catch (Exception ex)
            {
                var error = $"Error processing ASB message: {ex.Message}";
                this.logWriter.Log(Severity.Error, LogTag, error);
                this.activity.Response.Set(this.context, false);
                this.activity.Category.Set(this.context, "error");
                this.activity.Message.Set(this.context, error);
            }
        }
    }
}
