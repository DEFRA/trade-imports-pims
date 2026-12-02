namespace Defra.Imports.Plugins.ImporterNotification
{
    using System;
    using Defra.Imports.Application.IdentificationFormatting;
    using Defra.Imports.Dataverse.Extensions;
    using Defra.Imports.Dataverse.Model;
    using Defra.Imports.Infrastructure.Logging;
    using Defra.Imports.Infrastructure.Plugins;
    using Microsoft.Xrm.Sdk;

    /// <summary>
    /// Adapts the pre-operation, synchronous Create and Update steps of defraimp_importernotification to the
    /// <see cref="IIdentificationFormatter"/>. A step that does not match the registration contract fails. A failure to
    /// format is traced and then ignored, as the legacy plug-in did, after the values formatted so far were written.
    /// </summary>
    public sealed class PopulateIdentificationFormatJsonHandler : IPluginHandler
    {
        private const string PreImageName = "PreImage";
        private const string FailureText = "Error extracting and formatting id types. View the tracing service for more details";

        private readonly IIdentificationFormatter formatter;
        private readonly IPluginExecution execution;
        private readonly ILogWriter logger;

        /// <summary>Initializes a new instance of the <see cref="PopulateIdentificationFormatJsonHandler"/> class.</summary>
        /// <param name="formatter">The identification formatter.</param>
        /// <param name="execution">The current invocation's services.</param>
        /// <param name="logger">The log writer used to trace failures.</param>
        public PopulateIdentificationFormatJsonHandler(IIdentificationFormatter formatter, IPluginExecution execution, ILogWriter logger)
        {
            this.formatter = formatter ?? throw new ArgumentNullException(nameof(formatter));
            this.execution = execution ?? throw new ArgumentNullException(nameof(execution));
            this.logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        /// <inheritdoc/>
        public void Execute()
        {
            var context = this.execution.Context;
            var target = GetTarget(context);
            var preImage = GetPreImage(context);

            // The Target is a pre-operation Target, so setting values on it is the write: Dataverse saves it with the
            // operation and no Update is issued. Values that formatting did not produce are left alone.
            var result = this.formatter.Format(
                target.ToEntity<defraimp_ImporterNotification>().ToFormatIdentificationContext(preImage?.ToEntity<defraimp_ImporterNotification>()));

            if (result.FormattedCommodityComplements != null)
            {
                target[defraimp_ImporterNotification.Fields.defraimp_FormattedCommodityComplementsText] = result.FormattedCommodityComplements;
            }

            if (result.FormattedIdentification != null)
            {
                target[defraimp_ImporterNotification.Fields.defraimp_FormattedIdentificationofAnimalsText] = result.FormattedIdentification;
            }

            if (result.CommodityIdTypes != null)
            {
                target[defraimp_ImporterNotification.Fields.defraimp_CommodityIDTypes] = result.CommodityIdTypes;
            }

            if (result.NumberOfAnimals.HasValue)
            {
                target[defraimp_ImporterNotification.Fields.defraimp_commoditiesnumberofanimals] = result.NumberOfAnimals.Value;
            }

            if (result.Weight != null)
            {
                target[defraimp_ImporterNotification.Fields.defraimp_Weight] = result.Weight;
            }

            if (result.Failure != null)
            {
                // The failure text replaces the identifier types, and the failure is traced, not thrown.
                target[defraimp_ImporterNotification.Fields.defraimp_CommodityIDTypes] = FailureText;
                this.logger.Log(
                    Severity.Error,
                    nameof(PopulateIdentificationFormatJson),
                    $"{result.Failure.Message}{Environment.NewLine}{result.Failure.StackTrace}");
            }
        }

        private static Entity GetTarget(IPluginExecutionContext context)
        {
            // A mismatch with the registered step is a configuration error, so it fails loudly.
            if (context.PrimaryEntityName != defraimp_ImporterNotification.EntityLogicalName
                || context.Stage != PluginStages.PreOperation
                || context.Mode != PluginModes.Synchronous
                || !IsCreateOrUpdate(context.MessageName)
                || !context.InputParameters.TryGetValue(PluginInputParameters.Target, out var value)
                || !(value is Entity target))
            {
                throw new InvalidOperationException(
                    "This plug-in requires a synchronous pre-operation importer notification Create or Update with a Target.");
            }

            return target;
        }

        // Only an Update has a pre-image. The legacy plug-in failed with a KeyNotFoundException, outside its catch, when
        // an Update had none, so the step is required to supply it.
        private static Entity GetPreImage(IPluginExecutionContext context)
        {
            if (!string.Equals(context.MessageName, PluginMessages.Update, StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            if (!context.PreEntityImages.TryGetValue(PreImageName, out var preImage))
            {
                throw new InvalidOperationException("This plug-in requires an Update step to register a pre-image named PreImage.");
            }

            return preImage;
        }

        private static bool IsCreateOrUpdate(string messageName)
        {
            return string.Equals(messageName, PluginMessages.Create, StringComparison.OrdinalIgnoreCase)
                || string.Equals(messageName, PluginMessages.Update, StringComparison.OrdinalIgnoreCase);
        }
    }
}
