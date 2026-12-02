namespace Defra.Imports.Application.CountriesOfTransit
{
    using Microsoft.Xrm.Sdk;

    /// <summary>
    /// Replaces the countries of transit of an import record with those of an importer notification. It writes: it
    /// disassociates the existing countries and associates the notification's, each in its own request.
    /// </summary>
    public interface IImportRecordCountriesOfTransitPopulator
    {
        /// <summary>
        /// Disassociates the countries currently linked to the import record, then associates the countries linked to
        /// the importer notification. A request is sent only when there is at least one country to send.
        /// </summary>
        /// <param name="notification">The importer notification to take the countries from.</param>
        /// <param name="importRecord">The import record to give the countries to.</param>
        void PopulateFromNotification(EntityReference notification, EntityReference importRecord);
    }
}
