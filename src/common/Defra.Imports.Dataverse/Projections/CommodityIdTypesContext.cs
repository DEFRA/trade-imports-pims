namespace Defra.Imports.Dataverse.Projections
{
    /// <summary>
    /// The values of an ITAHC that are needed to format its commodity id types. Use
    /// <see cref="Defra.Imports.Dataverse.Extensions.ItahcExtensions.ToCommodityIdTypesContext(Defra.Imports.Dataverse.Model.defraimp_itahc)"/>
    /// to project an ITAHC onto it.
    /// </summary>
    public sealed class CommodityIdTypesContext
    {
        /// <summary>Initializes a new instance of the <see cref="CommodityIdTypesContext"/> class.</summary>
        /// <param name="commodityComplementsText">The commodity complements JSON, if any.</param>
        /// <param name="identificationOfAnimalsText">The identification of animals JSON, if any.</param>
        /// <param name="speciesNomination">The species name, if any.</param>
        public CommodityIdTypesContext(string commodityComplementsText, string identificationOfAnimalsText, string speciesNomination)
        {
            this.CommodityComplementsText = commodityComplementsText;
            this.IdentificationOfAnimalsText = identificationOfAnimalsText;
            this.SpeciesNomination = speciesNomination;
        }

        /// <summary>Gets the commodity complements JSON.</summary>
        public string CommodityComplementsText { get; }

        /// <summary>Gets the identification of animals JSON.</summary>
        public string IdentificationOfAnimalsText { get; }

        /// <summary>Gets the species name.</summary>
        public string SpeciesNomination { get; }
    }
}
