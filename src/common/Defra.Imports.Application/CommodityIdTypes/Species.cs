namespace Defra.Imports.Application.CommodityIdTypes
{
    /// <summary>A species in the commodity complements JSON of an ITAHC.</summary>
    public class Species
    {
        /// <summary>Gets or sets the species identifier, which the identification parameters refer to.</summary>
        public string SpeciesID { get; set; }

        /// <summary>Gets or sets the name of the species.</summary>
        public string SpeciesNomination { get; set; }
    }
}
