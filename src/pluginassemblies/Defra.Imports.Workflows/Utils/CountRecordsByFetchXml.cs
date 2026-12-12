namespace Defra.Imports.Workflows.Utils
{
    using System.Activities;
    using Defra.Imports.Infrastructure.Workflows;
    using Microsoft.Xrm.Sdk.Workflow;

    /// <summary>
    /// Counts the records that match FetchXML conditions. The class name, the activity registration and the
    /// arguments are retained; <see cref="CountRecordsByFetchXmlHandler"/> adapts the arguments and the shared
    /// application service builds and runs the query.
    /// </summary>
    public sealed class CountRecordsByFetchXml : WorkflowActivityBase<CountRecordsByFetchXmlHandler>
    {
        /// <summary>Initializes a new instance of the <see cref="CountRecordsByFetchXml"/> class.</summary>
        public CountRecordsByFetchXml()
            : base(WorkflowCompositionRoot.Root)
        {
        }

        /// <summary>Gets or sets the schema name of the table whose records are counted.</summary>
        [Input("Lookup Entity (Schema) Name")]
        [RequiredArgument]
        public InArgument<string> EntitySchemaName { get; set; }

        /// <summary>Gets or sets the FetchXML conditions, placed inside the filter of the query.</summary>
        [Input("Fetch XML Conditions")]
        [RequiredArgument]
        public InArgument<string> FetchXmlConditions { get; set; }

        /// <summary>Gets or sets the optional FetchXML link entities, placed after the filter of the query.</summary>
        [Input("Fetch XML Link Entities")]
        public InArgument<string> FetchXmlLinkEntities { get; set; }

        /// <summary>Gets or sets the number of records that match.</summary>
        [Output("Count")]
        public OutArgument<int> Count { get; set; }
    }
}
