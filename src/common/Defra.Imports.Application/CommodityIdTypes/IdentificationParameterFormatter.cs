namespace Defra.Imports.Application.CommodityIdTypes
{
    using System;
    using System.Linq;
    using System.Text;

    /// <summary>
    /// Builds the commodity id types text of an ITAHC from its identification parameters. Moved unchanged in behaviour
    /// from the legacy business logic.
    /// </summary>
    public class IdentificationParameterFormatter
    {
        private readonly string defaultSpeciesNomination;
        private readonly StringBuilder text = new StringBuilder();
        private readonly StringBuilder currentLine = new StringBuilder();

        /// <summary>Initializes a new instance of the <see cref="IdentificationParameterFormatter"/> class.</summary>
        /// <param name="defaultSpeciesNomination">The species name to use when the parameters do not give one.</param>
        public IdentificationParameterFormatter(string defaultSpeciesNomination)
        {
            this.defaultSpeciesNomination = defaultSpeciesNomination;
        }

        /// <summary>Gets the text built by the last call to <c>BuildFormattedAttributes</c>.</summary>
        public string CommodityIdTypes => this.text.ToString();

        /// <summary>Builds the text for a single parameter set, on one line with no line breaks.</summary>
        /// <param name="identParameterSet">The parameter set.</param>
        /// <param name="commodityComplements">The commodity complements that name the species.</param>
        public void BuildFormattedAttributes(IdentificationParameterSetObject identParameterSet, CommodityComplementObject commodityComplements)
        {
            this.ResetAttributes();
            identParameterSet.IdentificationParameterSet.IdentificationParameter.ForEach(x =>
            {
                this.currentLine.Append(this.ExtractIdentParameterData(x, commodityComplements));
            });

            this.InjectSpeciesNameIfEmpty();

            this.text.Append(this.currentLine);
            this.currentLine.Clear();
        }

        /// <summary>Builds the text for a list of parameter sets, each on its own line followed by a blank line.</summary>
        /// <param name="identParameterSetList">The parameter sets.</param>
        /// <param name="commodityComplements">The commodity complements that name the species.</param>
        public void BuildFormattedAttributes(IdentificationParameterSetList identParameterSetList, CommodityComplementObject commodityComplements)
        {
            this.ResetAttributes();
            identParameterSetList.IdentificationParameterSet.ForEach(x =>
            {
                x.IdentificationParameter.ForEach(y =>
                {
                    this.currentLine.Append(this.ExtractIdentParameterData(y, commodityComplements));
                });

                this.InjectSpeciesNameIfEmpty();

                this.text.Append(this.currentLine);
                this.text.Append(Environment.NewLine).Append(Environment.NewLine);
                this.currentLine.Clear();
            });
        }

        private void ResetAttributes()
        {
            this.text.Clear();
            this.currentLine.Clear();
        }

        private void InjectSpeciesNameIfEmpty()
        {
            // TODO: a value that merely contains the text "SpeciesName" is mistaken for a species name, so none is
            // injected. This is preserved from the legacy code and should be investigated.
            if (this.currentLine.ToString().IndexOf("SpeciesName", StringComparison.Ordinal) < 0)
            {
                this.currentLine.Insert(0, $"SpeciesName: {this.defaultSpeciesNomination}; ");
            }
        }

        private string ExtractIdentParameterData(IdentificationParameter parameter, CommodityComplementObject commodityComplements)
        {
            var extractedData = string.Empty;

            if (parameter.Key.Trim().Equals("species", StringComparison.Ordinal))
            {
                var speciesNomination = this.defaultSpeciesNomination;

                // TODO: this fails with a null reference when there are no commodity complements or they hold no
                // species list, and the caller then records the error text. This is preserved from the legacy code and
                // should be investigated.
                if (commodityComplements.CommodityComplement.Species.Count >= 1)
                {
                    var speciesIdToSearchFor = parameter.Data.Trim();
                    var species = commodityComplements.CommodityComplement.Species.FirstOrDefault(e => e.SpeciesID == speciesIdToSearchFor);
                    speciesNomination = species != null && !string.IsNullOrEmpty(species.SpeciesNomination) ? species.SpeciesNomination : this.defaultSpeciesNomination;
                }

                extractedData = $"SpeciesName: {speciesNomination}; ";
            }
            else if (parameter.Key.Trim().Equals("identsystem", StringComparison.Ordinal))
            {
                extractedData = parameter.Data.Trim() + ": ";
            }
            else if (parameter.Key.Trim().Equals("identnumber", StringComparison.Ordinal))
            {
                extractedData = parameter.Data.Trim() + "; ";
            }
            else if (parameter.Key.Trim().Equals("complement", StringComparison.Ordinal))
            {
                // The complement identifier is not part of the text, so it is skipped.
            }
            else
            {
                extractedData = $"{parameter.Key.Trim()}: {parameter.Data.Trim()}; ";
            }

            return extractedData;
        }
    }
}
