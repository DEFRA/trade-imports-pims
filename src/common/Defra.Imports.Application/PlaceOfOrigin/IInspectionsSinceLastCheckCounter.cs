namespace Defra.Imports.Application.PlaceOfOrigin
{
    using Defra.Imports.Dataverse.Projections;

    /// <summary>
    /// Keeps the number of applications since the last inspection of a place of origin up to date as import
    /// applications move to completion, or back from it.
    /// </summary>
    public interface IInspectionsSinceLastCheckCounter
    {
        /// <summary>
        /// Updates the count for a change to an import application. This reads the places of origin, and updates the
        /// count explicitly when it changes.
        /// </summary>
        /// <param name="before">The import application before the change.</param>
        /// <param name="after">The import application after the change.</param>
        void Count(PlaceOfOriginCountingContext before, PlaceOfOriginCountingContext after);
    }
}
