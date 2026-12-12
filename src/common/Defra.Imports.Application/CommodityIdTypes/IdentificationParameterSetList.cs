namespace Defra.Imports.Application.CommodityIdTypes
{
    using System.Collections.Generic;

    /// <summary>The root of the identification of animals JSON when it holds a list of parameter sets.</summary>
    public class IdentificationParameterSetList
    {
        /// <summary>Gets or sets the parameter sets.</summary>
        public List<IdentificationParameterSet> IdentificationParameterSet { get; set; }
    }
}
