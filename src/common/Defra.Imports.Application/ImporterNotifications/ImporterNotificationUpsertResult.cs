namespace Defra.Imports.Application.ImporterNotifications
{
    /// <summary>
    /// The outcome of processing a service bus message, which the activity reports through its outputs.
    /// </summary>
    public sealed class ImporterNotificationUpsertResult
    {
        /// <summary>Initializes a new instance of the <see cref="ImporterNotificationUpsertResult"/> class.</summary>
        /// <param name="succeeded">Whether the notification was created or updated.</param>
        /// <param name="category">The category of the outcome: success, noUpdate, draft, version or error.</param>
        /// <param name="message">The description of the outcome.</param>
        public ImporterNotificationUpsertResult(bool succeeded, string category, string message)
        {
            this.Succeeded = succeeded;
            this.Category = category;
            this.Message = message;
        }

        /// <summary>Gets a value indicating whether the notification was created or updated.</summary>
        public bool Succeeded { get; }

        /// <summary>Gets the category of the outcome: success, noUpdate, draft, version or error.</summary>
        public string Category { get; }

        /// <summary>Gets the description of the outcome.</summary>
        public string Message { get; }
    }
}
