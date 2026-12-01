namespace Defra.Imports.Plugins.ImportQuery
{
    using System;
    using Defra.Imports.Application.ImportQueries;
    using Defra.Imports.Dataverse.Extensions;
    using Defra.Imports.Dataverse.Model;
    using Defra.Imports.Infrastructure.Plugins;
    using Microsoft.Xrm.Sdk;

    /// <summary>
    /// Adapts the post-operation, synchronous Create step of defraimp_importquery to the
    /// <see cref="IImportQueryNoteCloner"/>. A step that does not match the registration contract fails. Any other
    /// failure is not caught, as the legacy plug-in did not catch it.
    /// </summary>
    public sealed class CloneProcessesImportQueryHandler : IPluginHandler
    {
        private readonly IImportQueryNoteCloner noteCloner;
        private readonly IPluginExecution execution;

        /// <summary>Initializes a new instance of the <see cref="CloneProcessesImportQueryHandler"/> class.</summary>
        /// <param name="noteCloner">The import query note cloner.</param>
        /// <param name="execution">The current invocation's services.</param>
        public CloneProcessesImportQueryHandler(IImportQueryNoteCloner noteCloner, IPluginExecution execution)
        {
            this.noteCloner = noteCloner ?? throw new ArgumentNullException(nameof(noteCloner));
            this.execution = execution ?? throw new ArgumentNullException(nameof(execution));
        }

        /// <inheritdoc/>
        public void Execute()
        {
            var context = this.execution.Context;

            // A mismatch with the registered step is a configuration error, so it fails loudly.
            if (context.PrimaryEntityName != defraimp_importquery.EntityLogicalName
                || context.Stage != PluginStages.PostOperation
                || context.Mode != PluginModes.Synchronous
                || !string.Equals(context.MessageName, PluginMessages.Create, StringComparison.OrdinalIgnoreCase)
                || !context.InputParameters.TryGetValue(PluginInputParameters.Target, out var value)
                || !(value is Entity target))
            {
                throw new InvalidOperationException(
                    "This plug-in requires a synchronous post-operation import query Create with a Target.");
            }

            // ToEntity shares the Target's attributes, and the projection then takes only the values that are needed.
            this.noteCloner.CloneNotes(target.ToEntity<defraimp_importquery>().ToCloneNotesContext());
        }
    }
}
