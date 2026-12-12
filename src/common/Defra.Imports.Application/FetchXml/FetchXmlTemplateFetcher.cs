namespace Defra.Imports.Application.FetchXml
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.RegularExpressions;
    using Defra.Imports.Infrastructure.Logging;
    using Microsoft.Xrm.Sdk;
    using Microsoft.Xrm.Sdk.Query;

    /// <inheritdoc/>
    public sealed class FetchXmlTemplateFetcher : IFetchXmlTemplateFetcher
    {
        private const string Tag = nameof(FetchXmlTemplateFetcher);

        private readonly IOrganizationService service;
        private readonly ILogWriter logWriter;

        /// <summary>Initializes a new instance of the <see cref="FetchXmlTemplateFetcher"/> class.</summary>
        /// <param name="service">The organisation service used to read the primary record and run the FetchXML.</param>
        /// <param name="logWriter">The log writer.</param>
        public FetchXmlTemplateFetcher(IOrganizationService service, ILogWriter logWriter)
        {
            this.service = service ?? throw new ArgumentNullException(nameof(service));
            this.logWriter = logWriter ?? throw new ArgumentNullException(nameof(logWriter));
        }

        /// <inheritdoc/>
        public IReadOnlyList<Entity> Fetch(string template, EntityReference primaryEntity)
        {
            if (string.IsNullOrEmpty(template))
            {
                throw new ArgumentException("No template provided", nameof(template));
            }

            if (primaryEntity == null)
            {
                throw new ArgumentNullException(nameof(primaryEntity));
            }

            this.logWriter.Log(Severity.Info, Tag, $"Fetching records by template for primary entity {primaryEntity.LogicalName} {primaryEntity.Id}");

            var fetchXml = this.Parse(template, primaryEntity);

            this.logWriter.Log(Severity.Info, Tag, $"Template parsed successfully: {fetchXml}");

            var results = this.service.RetrieveMultiple(new FetchExpression(fetchXml));

            this.logWriter.Log(Severity.Info, Tag, $"Fetched {results.Entities.Count} records.");

            return results.Entities;
        }

        private static string ConvertToFetchXmlValue(object attributeValue)
        {
            object replacement;
            if (attributeValue is EntityReference reference)
            {
                replacement = reference.Id.ToString("B", CultureInfo.CurrentCulture);
            }
            else if (attributeValue is Money money)
            {
                replacement = money.Value;
            }
            else if (attributeValue is OptionSetValue option)
            {
                replacement = option.Value;
            }
            else if (attributeValue is Guid id)
            {
                replacement = id.ToString("B", CultureInfo.CurrentCulture);
            }
            else
            {
                replacement = attributeValue;
            }

            return replacement?.ToString();
        }

        private string Parse(string template, EntityReference primaryEntity)
        {
            this.logWriter.Log(Severity.Info, Tag, $"Parsing FetchXML template for {primaryEntity.LogicalName} {primaryEntity.Id}.");

            var fieldPlaceholders = this.GetFieldPlaceholders(template);

            // TODO: a placeholder of the form {{name.value}} is recognised as an additional value, but nothing
            // supplies one, so the lookup below fails with a KeyNotFoundException. The legacy parser could be given
            // additional values, but neither activity ever did. This is preserved and should be investigated.
            var allPlaceholders = fieldPlaceholders.Concat(this.GetAdditionalPlaceholders(template)).OrderBy(placeholder => placeholder.Index);

            var placeholderValues = this.GetFieldPlaceholderValues(primaryEntity, fieldPlaceholders);

            return this.ReplaceTemplatePlaceholders(template, allPlaceholders, placeholderValues);
        }

        private string ReplaceTemplatePlaceholders(string template, IEnumerable<Match> matches, AttributeCollection values)
        {
            foreach (var placeholder in matches.Reverse())
            {
                // TODO: the value is looked up with the placeholder's own case, but the column was requested in lower
                // case and Dataverse returns lower case names, so a placeholder with a capital fails with a
                // KeyNotFoundException; so does an attribute that has no value on the record, because Dataverse
                // does not return it. Both are preserved from the legacy parser and should be investigated.
                var replacement = ConvertToFetchXmlValue(values[placeholder.Value]);
                this.logWriter.Log(Severity.Info, Tag, $"Replacing {placeholder.Value} placeholder with {replacement}.");

                // The placeholder is wrapped in two braces on each side, which are replaced with it.
                template = string.Concat(
                    template.Substring(0, placeholder.Index - 2),
                    replacement,
                    template.Substring(placeholder.Index - 2 + placeholder.Length + 4));
            }

            return template;
        }

        private IReadOnlyList<Match> GetFieldPlaceholders(string template)
        {
            var matches = Regex.Matches(template, @"(?<=\{\{)[^}.]*(?=\}\})").Cast<Match>().ToList();

            this.logWriter.Log(Severity.Info, Tag, $"{matches.Count} field placeholders found in template.");

            return matches;
        }

        private IReadOnlyList<Match> GetAdditionalPlaceholders(string template)
        {
            var matches = Regex.Matches(template, @"(?<=\{\{)\w*\.[^}]*(?=\}\})").Cast<Match>().ToList();

            this.logWriter.Log(Severity.Info, Tag, $"{matches.Count} additional placeholders found in template.");

            return matches;
        }

        private AttributeCollection GetFieldPlaceholderValues(EntityReference primaryEntity, IReadOnlyList<Match> matches)
        {
            this.logWriter.Log(Severity.Info, Tag, $"Retrieving placeholder fields from {primaryEntity.LogicalName} {primaryEntity.Id}.");

            var fields = matches.Select(match => match.Value.ToLowerInvariant()).ToArray();

            return fields.Length > 0
                ? this.service.Retrieve(primaryEntity.LogicalName, primaryEntity.Id, new ColumnSet(fields)).Attributes
                : new AttributeCollection();
        }
    }
}
