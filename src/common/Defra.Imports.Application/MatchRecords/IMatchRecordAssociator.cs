namespace Defra.Imports.Application.MatchRecords
{
    using Microsoft.Xrm.Sdk;

    /// <summary>
    /// Associates a match record with an import record.
    /// </summary>
    public interface IMatchRecordAssociator
    {
        /// <summary>
        /// Issues one <c>Associate</c> request, as the current user, that relates the match record to the import
        /// record through the named relationship. Nothing else is read or written.
        /// </summary>
        /// <param name="importRecord">The record that the association is made from; its logical name is used as given.</param>
        /// <param name="matchRecord">The record to associate; its table is not checked.</param>
        /// <param name="relationshipName">The schema name of the relationship, used as given.</param>
        void Associate(EntityReference importRecord, EntityReference matchRecord, string relationshipName);
    }
}
