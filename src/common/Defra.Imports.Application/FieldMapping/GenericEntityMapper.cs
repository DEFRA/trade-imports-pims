namespace Defra.Imports.Application.FieldMapping
{
    using System;
    using System.Collections.Generic;
    using Microsoft.Xrm.Sdk;

    /// <summary>
    /// Copies attributes from one record to another according to a map from the attribute to copy from to the
    /// attribute to copy to. An attribute that the source record does not hold is never copied, and neither method
    /// reads or writes to Dataverse.
    /// </summary>
    /// <typeparam name="TEntityToMapFrom">The type of the record to copy from.</typeparam>
    /// <typeparam name="TEntityToMapTo">The type of the record to copy to.</typeparam>
    public sealed class GenericEntityMapper<TEntityToMapFrom, TEntityToMapTo>
        where TEntityToMapFrom : Entity
        where TEntityToMapTo : Entity
    {
        private readonly Dictionary<string, string> fieldsToMap;

        /// <summary>Initializes a new instance of the <see cref="GenericEntityMapper{TEntityToMapFrom, TEntityToMapTo}"/> class.</summary>
        /// <param name="fieldsToMap">The attribute to copy from, with the attribute to copy to, for each mapping.</param>
        public GenericEntityMapper(Dictionary<string, string> fieldsToMap)
        {
            this.fieldsToMap = fieldsToMap ?? throw new ArgumentNullException(nameof(fieldsToMap));
        }

        /// <summary>
        /// Copies every mapped attribute that the source holds, replacing the value that the target holds. The target
        /// record that is passed in is changed.
        /// </summary>
        /// <param name="entityToMapFrom">The record to copy from.</param>
        /// <param name="entityToMapTo">The record to copy to.</param>
        /// <returns>The record that was copied to.</returns>
        public TEntityToMapTo MapAllFields(TEntityToMapFrom entityToMapFrom, TEntityToMapTo entityToMapTo)
        {
            foreach (var mapFromKey in this.fieldsToMap.Keys)
            {
                if (entityToMapFrom.Attributes.Contains(mapFromKey))
                {
                    var mapToKey = this.fieldsToMap[mapFromKey];
                    if (entityToMapTo.Attributes.Contains(mapToKey))
                    {
                        entityToMapTo.Attributes[mapToKey] = entityToMapFrom[mapFromKey];
                    }
                    else
                    {
                        entityToMapTo.Attributes.Add(new KeyValuePair<string, object>(mapToKey, entityToMapFrom[mapFromKey]));
                    }
                }
            }

            return entityToMapTo.ToEntity<TEntityToMapTo>();
        }

        /// <summary>
        /// Copies every mapped attribute that the source holds and the target does not. The target record that is passed
        /// in is changed.
        /// </summary>
        /// <param name="entityToMapFrom">The record to copy from.</param>
        /// <param name="entityToMapTo">The record to copy to.</param>
        /// <returns>The record that was copied to.</returns>
        public TEntityToMapTo MapEmptyFields(TEntityToMapFrom entityToMapFrom, TEntityToMapTo entityToMapTo)
        {
            foreach (var mapFromKey in this.fieldsToMap.Keys)
            {
                if (entityToMapFrom.Attributes.Contains(mapFromKey))
                {
                    var mapToKey = this.fieldsToMap[mapFromKey];
                    if (!entityToMapTo.Attributes.Contains(mapToKey))
                    {
                        entityToMapTo.Attributes.Add(new KeyValuePair<string, object>(mapToKey, entityToMapFrom[mapFromKey]));
                    }
                }
            }

            return entityToMapTo.ToEntity<TEntityToMapTo>();
        }
    }
}
