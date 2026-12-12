namespace Defra.Imports.Application.IdentificationFormatting
{
    using Defra.Imports.Dataverse.Projections;

    /// <summary>
    /// Formats the commodity complements and the identification of animals of an importer notification as text. It
    /// only computes; it never reads or writes Dataverse.
    /// </summary>
    public interface IIdentificationFormatter
    {
        /// <summary>
        /// Formats the JSON that the context holds. A failure to format is not thrown: it is returned in the result,
        /// together with whatever was formatted before it, so that the caller can apply the partial result as the
        /// legacy plug-in did.
        /// </summary>
        /// <param name="context">The JSON to format.</param>
        /// <returns>The values to write, and the failure if formatting stopped early.</returns>
        IdentificationFormatResult Format(FormatIdentificationContext context);
    }
}
