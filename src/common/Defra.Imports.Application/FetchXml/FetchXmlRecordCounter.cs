namespace Defra.Imports.Application.FetchXml
{
    using System;
    using System.Globalization;
    using System.Linq;
    using Defra.Imports.Infrastructure.Logging;
    using Microsoft.Xrm.Sdk;

    /// <inheritdoc/>
    public sealed class FetchXmlRecordCounter : IFetchXmlRecordCounter
    {
        private const string Tag = nameof(FetchXmlRecordCounter);

        private readonly IFetchXmlTemplateFetcher fetcher;
        private readonly ILogWriter logWriter;

        /// <summary>Initializes a new instance of the <see cref="FetchXmlRecordCounter"/> class.</summary>
        /// <param name="fetcher">Completes the FetchXML and runs it.</param>
        /// <param name="logWriter">The log writer.</param>
        public FetchXmlRecordCounter(IFetchXmlTemplateFetcher fetcher, ILogWriter logWriter)
        {
            this.fetcher = fetcher ?? throw new ArgumentNullException(nameof(fetcher));
            this.logWriter = logWriter ?? throw new ArgumentNullException(nameof(logWriter));
        }

        /// <inheritdoc/>
        public int Count(string entitySchemaName, string fetchXmlConditions, string fetchXmlLinkEntities, EntityReference primaryEntity)
        {
            var fetchXml =
                $"<fetch aggregate='true'><entity name='{entitySchemaName}' >" +
                $"<attribute name='statecode' alias='count' aggregate='count' />" +
                $"<filter>{fetchXmlConditions}</filter>{fetchXmlLinkEntities}" +
                $"</entity></fetch>";

            this.logWriter.Log(Severity.Info, Tag, $"Called to make request: {fetchXml}");

            var fetchResult = this.fetcher.Fetch(fetchXml, primaryEntity);

            // TODO: an aggregate fetch that returns no row fails here with an InvalidOperationException instead of
            // counting zero. This is preserved from the legacy activity and should be investigated.
            var aliasedValue = ((AliasedValue)fetchResult.First().Attributes["count"]).Value;
            return Convert.ToInt32(aliasedValue, CultureInfo.InvariantCulture);
        }
    }
}
