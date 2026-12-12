namespace Defra.Imports.Application.PlaceOfOrigin
{
    using Defra.Imports.Dataverse.Projections;

    /// <summary>
    /// Keeps the health certificate counter of the places of origin of import applications in step with their primary
    /// importer notification. It counts only when the TRACES setting is off.
    /// </summary>
    public interface IPrimaryImporterNotificationCounter
    {
        /// <summary>
        /// Updates the counters for a change to an import application. This reads the TRACES setting and the places of
        /// origin, and updates a counter explicitly when it changes.
        /// </summary>
        /// <param name="before">The import application before the change, or null for a Create.</param>
        /// <param name="after">The import application after the change, or null for a Delete.</param>
        void Count(PlaceOfOriginCountingContext before, PlaceOfOriginCountingContext after);
    }
}
