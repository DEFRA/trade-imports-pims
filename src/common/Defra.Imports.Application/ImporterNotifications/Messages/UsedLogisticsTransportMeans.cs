namespace Defra.Imports.Application.ImporterNotifications.Messages
{
    using System.Runtime.Serialization;

    /// <summary>
    /// Used logistics transport means details.
    /// </summary>
    [DataContract]
    public class UsedLogisticsTransportMeans
    {
        /// <summary>
        /// Gets name.
        /// </summary>
        [DataMember(Name = "name")]
        public string Name { get; internal set; }
    }
}
