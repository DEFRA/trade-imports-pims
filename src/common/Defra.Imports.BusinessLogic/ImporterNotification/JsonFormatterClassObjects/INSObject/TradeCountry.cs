namespace Defra.Imports.BusinessLogic.ImporterNotification.JsonFormatterClassObjects.INSObject
{
    using System.Runtime.Serialization;

    /// <summary>
    /// Trade country details.
    /// </summary>
    [DataContract]
    public class TradeCountry
    {
        /// <summary>
        /// Gets code.
        /// </summary>
        [DataMember(Name = "code")]
        public CodedValue Code { get; internal set; }

        /// <summary>
        /// Gets region of origin code.
        /// </summary>
        [DataMember(Name = "regionOfOriginCode")]
        public string RegionOfOriginCode { get; internal set; }

        /// <summary>
        /// Gets subordinate trade country sub divisions.
        /// </summary>
        [DataMember(Name = "subordinateTradeCountrySubDivision")]
        public SubordinateTradeCountrySubDivision SubordinateTradeCountrySubDivision { get; internal set; }
    }
}