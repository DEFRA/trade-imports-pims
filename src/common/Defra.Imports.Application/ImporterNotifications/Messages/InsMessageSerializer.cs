namespace Defra.Imports.Application.ImporterNotifications.Messages
{
    using System.IO;
    using System.Runtime.Serialization.Json;
    using System.Text;

    /// <summary>
    /// Reads the JSON messages that the INS portal sends, using the settings of the legacy deserialiser.
    /// </summary>
    public static class InsMessageSerializer
    {
        /// <summary>
        /// Converts a JSON string to an instance of the specified message type.
        /// </summary>
        /// <typeparam name="T">The message type.</typeparam>
        /// <param name="json">The JSON representation of the type.</param>
        /// <returns>The message.</returns>
        public static T Deserialize<T>(string json)
        {
            using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(json)))
            {
                var settings = new DataContractJsonSerializerSettings
                {
                    UseSimpleDictionaryFormat = true,
                };

                var serializer = new DataContractJsonSerializer(typeof(T), settings);
                return (T)serializer.ReadObject(stream);
            }
        }
    }
}
