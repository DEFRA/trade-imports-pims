namespace Defra.Imports.Application.CountriesOfTransit
{
    using System;

    /// <summary>
    /// Replaces the countries of transit of an importer notification with the countries that it names. It writes:
    /// it disassociates the existing countries and associates the new ones, each in its own request.
    /// </summary>
    public interface ICountriesOfTransitReplacer
    {
        /// <summary>Replaces the countries of transit of the importer notification.</summary>
        /// <param name="notificationId">The identifier of the importer notification.</param>
        /// <param name="routeTransitingStates">
        /// The comma-separated country codes or names that the notification holds. Null does nothing: nothing is read
        /// or written.
        /// </param>
        void Replace(Guid notificationId, string routeTransitingStates);
    }
}
