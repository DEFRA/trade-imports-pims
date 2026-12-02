namespace Defra.Imports.Application.IdentificationFormatting
{
    using System.Collections.Generic;
    using System.Runtime.Serialization;

    /// <summary>
    /// An entry of the identification of animals JSON of an importer notification. The member names are those of the JSON.
    /// </summary>
    [DataContract]
    public sealed class NotificationIdentification
    {
        /// <summary>Gets or sets the complement identifier.</summary>
        [DataMember(Name = "complementID")]
        public int ComplementId { get; set; }

        /// <summary>Gets or sets the species identifier.</summary>
        [DataMember(Name = "speciesID")]
        public string SpeciesId { get; set; }

        /// <summary>Gets or sets the key data pairs.</summary>
        [DataMember(Name = "keyDataPair")]
        public List<NotificationKeyDataPair> KeyDataPairs { get; set; }

        /// <summary>Gets or sets the identifiers.</summary>
        [DataMember(Name = "identifiers")]
        public List<NotificationIdentifier> Identifiers { get; set; }
    }
}
