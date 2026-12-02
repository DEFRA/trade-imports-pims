namespace Defra.Imports.Application.CommodityIdTypes
{
    using Defra.Imports.Dataverse.Projections;

    /// <summary>
    /// Formats the commodity id types text of an ITAHC from the commodity complements and identification of animals
    /// JSON that it holds.
    /// </summary>
    public interface ICommodityIdTypesFormatter
    {
        /// <summary>
        /// Formats the text. It only computes and writes nothing. Each value is taken from the target, or from the
        /// pre-image when the target has none, so that an Update that changes only one attribute still has the others.
        /// </summary>
        /// <param name="target">The values of the ITAHC that is being created or updated.</param>
        /// <param name="preImage">The values of the ITAHC before an Update, or null on a Create.</param>
        /// <returns>
        /// The text, which may be empty, or null when there is no identification of animals JSON to format. It throws
        /// when either JSON cannot be read or does not have the shape that the formatting needs.
        /// </returns>
        string Format(CommodityIdTypesContext target, CommodityIdTypesContext preImage);
    }
}
