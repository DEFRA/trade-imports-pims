namespace Defra.Imports.Application.IdentificationFormatting
{
    using System.Runtime.Serialization;

    /// <summary>
    /// A commodity complement in the JSON of an importer notification. The member names are those of the JSON.
    /// </summary>
    [DataContract]
    public sealed class NotificationCommodityComplement
    {
        /// <summary>Gets or sets the commodity identifier.</summary>
        [DataMember(Name = "commodityID")]
        public string CommodityId { get; set; }

        /// <summary>Gets or sets the commodity description.</summary>
        [DataMember(Name = "commodityDescription")]
        public string CommodityDescription { get; set; }

        /// <summary>Gets or sets the complement identifier.</summary>
        [DataMember(Name = "complementID")]
        public int ComplementId { get; set; }

        /// <summary>Gets or sets the complement name.</summary>
        [DataMember(Name = "complementName")]
        public string ComplementName { get; set; }

        /// <summary>Gets or sets the species identifier.</summary>
        [DataMember(Name = "speciesID")]
        public string SpeciesId { get; set; }

        /// <summary>Gets or sets the species name.</summary>
        [DataMember(Name = "speciesName")]
        public string SpeciesName { get; set; }

        /// <summary>Gets or sets the species type.</summary>
        [DataMember(Name = "speciesType")]
        public string SpeciesType { get; set; }

        /// <summary>Gets or sets the species class name.</summary>
        [DataMember(Name = "speciesClassName")]
        public string SpeciesClassName { get; set; }

        /// <summary>Gets or sets the species class.</summary>
        [DataMember(Name = "speciesClass")]
        public string SpeciesClass { get; set; }

        /// <summary>Gets or sets the species nomination.</summary>
        [DataMember(Name = "speciesNomination")]
        public string SpeciesNomination { get; set; }

        /// <summary>Gets or sets the species common name.</summary>
        [DataMember(Name = "speciesCommonName")]
        public string SpeciesCommonName { get; set; }
    }
}
