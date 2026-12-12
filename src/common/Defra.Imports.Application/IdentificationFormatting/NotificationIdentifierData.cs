namespace Defra.Imports.Application.IdentificationFormatting
{
    using System.Runtime.Serialization;

    /// <summary>
    /// The identifying values of an identifier. The member names are those of the JSON.
    /// </summary>
    [DataContract]
    public sealed class NotificationIdentifierData
    {
        /// <summary>Gets or sets the microchip number.</summary>
        [DataMember(Name = "microchip")]
        public string Microchip { get; set; }

        /// <summary>Gets or sets the passport number.</summary>
        [DataMember(Name = "passport")]
        public string Passport { get; set; }

        /// <summary>Gets or sets the leg ring number.</summary>
        [DataMember(Name = "leg_ring")]
        public string LegRing { get; set; }

        /// <summary>Gets or sets the tattoo.</summary>
        [DataMember(Name = "tattoo")]
        public string Tattoo { get; set; }

        /// <summary>Gets or sets the horse name.</summary>
        [DataMember(Name = "horse_name")]
        public string HorseName { get; set; }
    }
}
