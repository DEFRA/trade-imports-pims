namespace Defra.Imports.Application.CommodityIdTypes
{
    /// <summary>A key and its data in the identification of animals JSON of an ITAHC.</summary>
    public class IdentificationParameter
    {
        /// <summary>Gets or sets the key, such as species, identsystem or identnumber.</summary>
        public string Key { get; set; }

        /// <summary>Gets or sets the data for the key.</summary>
        public string Data { get; set; }
    }
}
