namespace Defra.Imports.Application.RiskAssessments
{
    using System;

    /// <summary>
    /// Flags an import application for inspection once enough import applications have been counted. Despite the name
    /// of the activity that uses it, nothing is random: the decision compares a counter with a configured threshold.
    /// </summary>
    public interface IRandomRiskAssessor
    {
        /// <summary>
        /// Retrieves the import application and, unless its risk level is already P1 (see the remarks), compares the
        /// import application record count with the inspection coverage count. When the count has reached the
        /// coverage count, this updates the import application to the P1 risk level with the status "Random
        /// inspection", and then updates the autonumber to reset the count to zero. Otherwise nothing is written.
        /// </summary>
        /// <remarks>
        /// The check for an application that is already P1 never succeeds, so such an application is assessed like any
        /// other. A missing P1 risk level or autonumber fails with a null reference or an
        /// <see cref="Microsoft.Xrm.Sdk.InvalidPluginExecutionException"/>, and a coverage count that is not a whole
        /// number with an <see cref="System.Activities.InvalidWorkflowException"/>.
        /// </remarks>
        /// <param name="importApplicationId">The identifier of the import application.</param>
        void Assess(Guid importApplicationId);
    }
}
