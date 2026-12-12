namespace Defra.Imports.Application.DevolvedOffices
{
    using Microsoft.Xrm.Sdk;

    /// <summary>
    /// Resolves the devolved office that deals with a place of destination postcode. It only reads; it never writes.
    /// </summary>
    public interface IDevolvedOfficeResolver
    {
        /// <summary>
        /// Finds the devolved office of the postcode region with the longest matching prefix of the postcode, trying
        /// prefixes of four characters down to one. If no region matches, or there is no postcode, the unknown
        /// devolved office from the configuration parameters is returned.
        /// </summary>
        /// <param name="postcode">The postcode. Null, or one with no characters other than spaces, has no region.</param>
        /// <returns>
        /// A reference to the devolved office team. It is null if the matching postcode region has no devolved
        /// office, which the caller sets as it is.
        /// </returns>
        EntityReference Resolve(string postcode);
    }
}
