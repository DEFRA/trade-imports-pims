namespace Defra.Imports.Application.IdentificationFormatting
{
    using System.Runtime.Serialization;

    /// <summary>
    /// A key data pair of the identification of animals JSON. The member names are those of the JSON.
    /// </summary>
    [DataContract]
    public sealed class NotificationKeyDataPair
    {
        /// <summary>Gets or sets the key.</summary>
        [DataMember(Name = "key")]
        public string Key { get; set; }

        /// <summary>Gets or sets the data.</summary>
        [DataMember(Name = "data")]
        public string Data { get; set; }
    }
}
