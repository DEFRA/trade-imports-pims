namespace Defra.Imports.Application.CommodityIdTypes
{
    using System.Collections.Generic;

    /// <summary>A commodity complement in the commodity complements JSON of an ITAHC.</summary>
    public class CommodityComplement
    {
        /// <summary>Gets or sets the commodity code.</summary>
        public string CommodityCode { get; set; }

        /// <summary>Gets or sets the complement identifier.</summary>
        public string ComplementID { get; set; }

        /// <summary>Gets or sets the species type.</summary>
        public string SpeciesType { get; set; }

        /// <summary>Gets or sets the species model.</summary>
        public string SpeciesModel { get; set; }

        /// <summary>Gets or sets the species of the complement.</summary>
        public List<Species> Species { get; set; }
    }
}
