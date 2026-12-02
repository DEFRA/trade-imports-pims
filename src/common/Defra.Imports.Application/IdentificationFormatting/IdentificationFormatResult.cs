namespace Defra.Imports.Application.IdentificationFormatting
{
    using System;

    /// <summary>
    /// The values that formatting produced for an importer notification. A null value is not written; an empty one is.
    /// The formatter fills it in as it goes, so after a failure it holds what was produced before the failure.
    /// </summary>
    public sealed class IdentificationFormatResult
    {
        /// <summary>Gets or sets the formatted commodity complements text, or null if it is not written.</summary>
        public string FormattedCommodityComplements { get; set; }

        /// <summary>Gets or sets the formatted identification of animals text, or null if it is not written.</summary>
        public string FormattedIdentification { get; set; }

        /// <summary>Gets or sets the identifier types text, or null if it is not written.</summary>
        public string CommodityIdTypes { get; set; }

        /// <summary>Gets or sets the number of animals, or null if it is not written.</summary>
        public int? NumberOfAnimals { get; set; }

        /// <summary>Gets or sets the weight, or null if it is not written.</summary>
        public string Weight { get; set; }

        /// <summary>Gets or sets the failure that stopped formatting, or null if it completed.</summary>
        public Exception Failure { get; set; }
    }
}
