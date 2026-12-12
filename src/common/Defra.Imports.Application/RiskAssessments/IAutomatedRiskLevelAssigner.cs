namespace Defra.Imports.Application.RiskAssessments
{
    using System;

    /// <summary>
    /// Assigns an import application the risk level that is registered for its country of origin and commodity type.
    /// </summary>
    public interface IAutomatedRiskLevelAssigner
    {
        /// <summary>
        /// Retrieves the import application and updates it, once, with a risk level and a status. If the application has
        /// no country of origin or no commodity type, the risk level is cleared and the status is "missing data". If a
        /// registration for the pair carries a risk level, the application takes it with the status "automatically risk
        /// assessed". Otherwise (no registration, or one without a risk level) the risk level is cleared and the status
        /// is "no corresponding risk level".
        /// </summary>
        /// <remarks>
        /// A failure to retrieve, query or update is not caught. When several registrations match, the first returned is
        /// used.
        /// </remarks>
        /// <param name="importApplicationId">The identifier of the import application.</param>
        void Assign(Guid importApplicationId);
    }
}
