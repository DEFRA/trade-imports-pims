namespace Defra.Imports.Dataverse.Projections
{
    /// <summary>
    /// The values of an importer notification that are needed to format its commodity complements and its
    /// identification of animals. Use
    /// <see cref="Defra.Imports.Dataverse.Extensions.ImporterNotificationExtensions.ToFormatIdentificationContext(Defra.Imports.Dataverse.Model.defraimp_ImporterNotification, Defra.Imports.Dataverse.Model.defraimp_ImporterNotification)"/>
    /// to project an importer notification onto it.
    /// </summary>
    public sealed class FormatIdentificationContext
    {
        /// <summary>Initializes a new instance of the <see cref="FormatIdentificationContext"/> class.</summary>
        /// <param name="commodityComplementsJson">The commodity complements JSON, from the notification or else its pre-image.</param>
        /// <param name="identificationJson">The identification of animals JSON, from the notification or else its pre-image.</param>
        /// <param name="holdsCommodityComplements">Whether the notification itself holds the commodity complements attribute.</param>
        public FormatIdentificationContext(string commodityComplementsJson, string identificationJson, bool holdsCommodityComplements)
        {
            this.CommodityComplementsJson = commodityComplementsJson;
            this.IdentificationJson = identificationJson;
            this.HoldsCommodityComplements = holdsCommodityComplements;
        }

        /// <summary>Gets the commodity complements JSON, which is empty or null when there is none.</summary>
        public string CommodityComplementsJson { get; }

        /// <summary>Gets the identification of animals JSON, which is empty or null when there is none.</summary>
        public string IdentificationJson { get; }

        /// <summary>
        /// Gets a value indicating whether the notification itself holds the commodity complements attribute. The
        /// commodity complements are formatted for the notification only when it does; one that comes from the
        /// pre-image alone is read for the species names but not formatted.
        /// </summary>
        public bool HoldsCommodityComplements { get; }
    }
}
