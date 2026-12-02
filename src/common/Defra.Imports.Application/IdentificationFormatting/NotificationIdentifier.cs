namespace Defra.Imports.Application.IdentificationFormatting
{
    using System.Runtime.Serialization;

    /// <summary>
    /// An identifier of the identification of animals JSON. The member names are those of the JSON.
    /// </summary>
    [DataContract]
    public sealed class NotificationIdentifier
    {
        /// <summary>Gets or sets the species number.</summary>
        [DataMember(Name = "speciesNumber")]
        public string SpeciesNumber { get; set; }

        /// <summary>Gets or sets the identifying values.</summary>
        [DataMember(Name = "data")]
        public NotificationIdentifierData Data { get; set; }
    }
}
