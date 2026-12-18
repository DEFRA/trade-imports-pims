namespace Defra.Imports.Scenarios.Fakers
{
    using System;
    using Defra.Imports.Model;
    using Microsoft.Xrm.Sdk;

    /// <summary>
    /// A <see cref="RecordFaker{TEntity}"/> for <see cref="defraimp_animal"/> records - the child records shown in the
    /// Animal Details subgrid of a GBN-AG commodity species.
    /// </summary>
    public class AnimalFaker : RecordFaker<defraimp_animal>
    {
        // Same defra_country reference records as ImporterNotificationFaker (data/core/extract/core_defra_country_1.json).
        private static readonly Guid[] CountryIds =
        {
            new Guid("0a9db7ed-b2d3-e911-a861-000d3ab1dad7"), // United Kingdom of Great Britain and Northern Ireland (GB)
            new Guid("be9bb7ed-b2d3-e911-a861-000d3ab1dad7"), // France (FR)
            new Guid("fe9bb7ed-b2d3-e911-a861-000d3ab1dad7"), // Republic of Ireland (IE)
            new Guid("649cb7ed-b2d3-e911-a861-000d3ab1dad7"), // Netherlands (NL)
        };

        /// <summary>
        /// Initializes a new instance of the <see cref="AnimalFaker"/> class.
        /// </summary>
        public AnimalFaker()
        {
            // The Species and Importer Notification lookups are set by the parent records when the animal is deep inserted.
            this.RuleFor(a => a.defraimp_Name, f => f.Random.AlphaNumeric(8).ToUpperInvariant());
            this.RuleFor(a => a.defraimp_addressline1, f => f.Address.StreetAddress());
            this.RuleFor(a => a.defraimp_addressline2, f => f.Address.SecondaryAddress());
            this.RuleFor(a => a.defraimp_city, f => f.Address.City());
            this.RuleFor(a => a.defraimp_county, f => f.Address.County());
            this.RuleFor(a => a.defraimp_postcode, f => f.Address.ZipCode());
            this.RuleFor(a => a.defraimp_country, f => new EntityReference(defra_country.EntityLogicalName, f.PickRandom(CountryIds)));
            this.RuleFor(a => a.defraimp_telephone, f => f.Random.ReplaceNumbers("07#########"));
            this.RuleFor(a => a.defraimp_email, f => f.Internet.Email());
            this.RuleFor(a => a.defraimp_identifier_animal_defraimp_animal, f => new IdentifierFaker().Generate(1));
        }
    }
}
