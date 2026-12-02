namespace Defra.Imports.Application.ImporterNotifications
{
    /// <summary>
    /// Creates or updates an importer notification, and its commodity complements, from a service bus message.
    /// </summary>
    public interface IImporterNotificationUpserter
    {
        /// <summary>
        /// Processes a service bus message. Persistence is explicit: a notification is created or updated, and its
        /// commodity complements are replaced, only when the outcome is a success. A failure while processing is
        /// reported in the result and is not thrown.
        /// </summary>
        /// <param name="message">The service bus message, as JSON.</param>
        /// <returns>The outcome of processing the message.</returns>
        ImporterNotificationUpsertResult Upsert(string message);
    }
}
