namespace Defra.Imports.Application.ImporterNotifications.Messages
{
    using System.Runtime.Serialization;

    /// <summary>
    /// Function type code details.
    /// </summary>
    [DataContract]
    public class FunctionTypeCode
    {
        /// <summary>
        /// Gets content.
        /// </summary>
        [DataMember(Name = "content")]
        public string Content { get; internal set; }
    }
}