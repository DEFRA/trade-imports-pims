namespace Defra.Imports.Application.PlaceOfOrigin
{
    using System;

    /// <summary>
    /// Is meant to decrement the counters of the place of origin of an import application. The legacy activity that
    /// this serves reads the import application and its place of origin and then stops, so nothing is decremented.
    /// </summary>
    public interface IPlaceOfOriginCounterDecrementer
    {
        /// <summary>
        /// Reads the place of origin of an import application. This does not write, and it fails with a
        /// <see cref="NullReferenceException"/> if the import application has no place of origin.
        /// </summary>
        /// <param name="importApplicationId">The identifier of the import application.</param>
        void Decrement(Guid importApplicationId);
    }
}
