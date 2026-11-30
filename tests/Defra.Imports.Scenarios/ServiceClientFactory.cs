namespace Defra.Imports.Scenarios
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Defra.Imports.Scenarios.Extensions;
    using Microsoft.Extensions.Logging;
    using Microsoft.PowerPlatform.Dataverse.Client;

    /// <summary>
    /// Base integration test class.
    /// </summary>
    public class ServiceClientFactory : IDisposable
    {
        private readonly ServiceClient baseClient;
        private readonly ILogger logger;
        private readonly UserPoolService userPoolService;

        // Plain fields, not AsyncLocal: a new factory instance must be constructed per test (see
        // CreateBaseClient), so this cache is never shared between tests and needs no ambient-context isolation.
        private readonly Dictionary<string, ServiceClient> personaClients = new Dictionary<string, ServiceClient>();
        private readonly Dictionary<string, string> personaUsernames = new Dictionary<string, string>();
        private readonly HashSet<string> appUserPersonaKeys = new HashSet<string>();

        private bool disposedValue;

        /// <summary>
        /// Initializes a new instance of the <see cref="ServiceClientFactory"/> class. Construct a new instance for every test; <paramref name="baseClient"/> and <paramref name="userPoolService"/> should instead be created once (see <see cref="CreateBaseClient"/>) and shared across every instance, since they are not owned or disposed by the factory.
        /// </summary>
        /// <param name="baseClient">The shared base <see cref="ServiceClient"/> connection that persona and app user clients are cloned from. Not owned by the factory - the caller remains responsible for disposing it once, after every factory instance sharing it has been disposed.</param>
        /// <param name="userPoolService">The shared user pool service used to resolve persona-based clients via <see cref="GetClientAsync(Persona[])"/>. May be <c>null</c> if persona-based clients are not required. Not owned by the factory - the caller remains responsible for disposing it once, after every factory instance sharing it has been disposed.</param>
        /// <param name="logger">The logger.</param>
        public ServiceClientFactory(ServiceClient baseClient, UserPoolService userPoolService = null, ILogger logger = null)
        {
            this.baseClient = baseClient ?? throw new ArgumentNullException(nameof(baseClient));
            this.userPoolService = userPoolService;
            this.logger = logger;
        }

        /// <summary>
        /// Creates the shared base <see cref="ServiceClient"/> connection that every <see cref="ServiceClientFactory"/> instance for a test run is constructed from, applying the recommended connection tuning once.
        /// </summary>
        /// <param name="url">The environment URL.</param>
        /// <param name="clientId">The client ID of the application user.</param>
        /// <param name="clientSecret">The client secret of the application user.</param>
        /// <param name="logger">The logger.</param>
        /// <returns>The base <see cref="ServiceClient"/>, to be shared across every <see cref="ServiceClientFactory"/> instance for the test run and disposed once, after every instance has been disposed.</returns>
        public static ServiceClient CreateBaseClient(Uri url, Guid clientId, string clientSecret, ILogger logger = null)
        {
            if (url is null)
            {
                throw new ArgumentNullException(nameof(url));
            }

            if (string.IsNullOrEmpty(clientSecret))
            {
                throw new ArgumentException($"'{nameof(clientSecret)}' cannot be null or empty.", nameof(clientSecret));
            }

            // Taken from https://github.com/microsoft/PowerApps-Samples/tree/master/dataverse/Xrm%20Tooling/TPLCrmServiceClient.
            OptimiseThreads();
            OptimiseConnections();

            return new ServiceClient(url, clientId.ToString(), clientSecret, true, logger);
        }

        /// <summary>
        /// Gets a <see cref="ServiceClient"/> instance authenticated with the configured application user.
        /// </summary>
        /// <returns>A <see cref="ServiceClient"/> instance.</returns>
        public ServiceClient GetAppUserClient()
        {
            return this.baseClient.Clone();
        }

        /// <summary>
        /// Gets a <see cref="ServiceClient"/> instance impersonating the given system user.
        /// </summary>
        /// <param name="systemUserId">The ID of the user to impersonate.</param>
        /// <returns>A <see cref="ServiceClient"/> instance authenticated as the given persona.</returns>
        public ServiceClient GetClient(Guid systemUserId)
        {
            this.logger?.LogInformation($"Getting client for system user ID: {systemUserId}.");

            var impersonatedClient = this.baseClient.Clone();
            impersonatedClient.CallerId = systemUserId;

            this.logger?.LogInformation($"Authenticated as caller ID: {systemUserId}.");

            return impersonatedClient;
        }

        /// <summary>
        /// Gets a <see cref="ServiceClient"/> instance authenticated as a user with exactly the given personas, borrowing a user from the configured <see cref="UserPoolService"/>. Distinct persona combinations are acquired and cached independently on this instance, so this method may be called for several different combinations without releasing in between - the caller is responsible for retaining each client for the duration it is needed and eventually calling <see cref="ReleaseClientAsync"/>, rather than the factory disposing them early.
        /// </summary>
        /// <param name="personas">The personas the returned user must have.</param>
        /// <returns>A <see cref="ServiceClient"/> instance authenticated as a user with the given personas.</returns>
        /// <exception cref="InvalidOperationException">Thrown if no user pool service has been configured.</exception>
        public async Task<ServiceClient> GetClientAsync(params Persona[] personas)
        {
            if (personas is null)
            {
                throw new ArgumentNullException(nameof(personas));
            }

            if (personas.Length == 0)
            {
                throw new ArgumentException("At least one persona must be specified.", nameof(personas));
            }

            var key = PersonaSetKey.Create(personas);

            if (this.personaClients.TryGetValue(key, out var existingClient))
            {
                return existingClient;
            }

            this.logger?.LogInformation($"Getting client for personas: {string.Join(", ", personas)}.");

            var appId = this.userPoolService?.TryGetAppId(personas);
            if (appId.HasValue)
            {
                var systemUserId = await this.baseClient.RetrieveUserIdAsync(appId.Value.ToString()).ConfigureAwait(false);
                var client = this.baseClient.Clone();
                client.CallerId = systemUserId;
                this.personaClients[key] = client;
                this.personaUsernames[key] = appId.Value.ToString();
                this.appUserPersonaKeys.Add(key);
                this.logger?.LogInformation($"Authenticated as application user ID: {systemUserId}.");
                return client;
            }

            if (personas.Length == 1 && personas[0] == Persona.LogicApp)
            {
                // No app user is configured for the Logic App persona in this environment, so fall back to the
                // configured application user that the base client authenticates as, rather than waiting on the pool.
                var appUserClient = this.baseClient.Clone();
                this.personaClients[key] = appUserClient;
                this.personaUsernames[key] = "base-app-user";
                this.appUserPersonaKeys.Add(key);
                this.logger?.LogInformation("No Logic App app ID configured; using the base application user.");
                return appUserClient;
            }

            if (this.userPoolService is null)
            {
                throw new InvalidOperationException("No user pool service has been configured for this factory.");
            }

            var username = await this.userPoolService.GetAsync(personas).ConfigureAwait(false);
            ServiceClient impersonatedClient = null;

            try
            {
                var systemUserId = await this.baseClient.RetrieveUserIdAsync(username).ConfigureAwait(false);

                impersonatedClient = this.baseClient.Clone();
                impersonatedClient.CallerId = systemUserId;

                this.personaClients[key] = impersonatedClient;
                this.personaUsernames[key] = username;

                this.logger?.LogInformation($"Authenticated as caller ID: {systemUserId}.");

                return impersonatedClient;
            }
            catch
            {
                this.personaClients.Remove(key);
                this.personaUsernames.Remove(key);

                if (impersonatedClient != null)
                {
                    impersonatedClient.Dispose();
                }

                try
                {
                    await this.userPoolService.ReleaseAsync(username).ConfigureAwait(false);
                }
                catch
                {
                    // Preserve the original creation failure while still releasing any acquired user if possible.
                }

                throw;
            }
        }

        /// <summary>
        /// Registers a user that has already been acquired from the pool elsewhere in the test (e.g. for UI login) so that subsequent calls to <see cref="GetClientAsync(Persona[])"/> for the same personas reuse that user instead of acquiring a second one. The user is not released by this factory; the original acquirer remains responsible for releasing it.
        /// </summary>
        /// <param name="username">The username of the already-acquired user.</param>
        /// <param name="personas">The personas the user was acquired for.</param>
        /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
        public async Task RegisterHeldUserAsync(string username, params Persona[] personas)
        {
            if (string.IsNullOrWhiteSpace(username))
            {
                throw new ArgumentException($"'{nameof(username)}' cannot be null or empty.", nameof(username));
            }

            if (personas is null || personas.Length == 0)
            {
                throw new ArgumentException("At least one persona must be specified.", nameof(personas));
            }

            var key = PersonaSetKey.Create(personas);

            if (this.personaClients.ContainsKey(key))
            {
                return;
            }

            var systemUserId = await this.baseClient.RetrieveUserIdAsync(username).ConfigureAwait(false);
            var client = this.baseClient.Clone();
            client.CallerId = systemUserId;

            this.personaClients[key] = client;
            this.personaUsernames[key] = username;
            this.appUserPersonaKeys.Add(key);

            this.logger?.LogInformation($"Reusing held user '{username}' (caller ID: {systemUserId}) for personas: {string.Join(", ", personas)}.");
        }

        /// <summary>
        /// Releases every persona client currently held by this instance
        /// </summary>
        /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
        public async Task ReleaseClientAsync()
        {
            if (this.personaUsernames.Count == 0)
            {
                return;
            }

            foreach (var kvp in this.personaUsernames.Where(kvp => !this.appUserPersonaKeys.Contains(kvp.Key)))
            {
                await this.userPoolService.ReleaseAsync(kvp.Value).ConfigureAwait(false);
            }

            this.personaUsernames.Clear();
            this.appUserPersonaKeys.Clear();

            foreach (var client in this.personaClients.Values)
            {
                client.Dispose();
            }

            this.personaClients.Clear();
        }

        /// <summary>
        /// Disposes the test class.
        /// </summary>
        public void Dispose()
        {
            this.Dispose(disposing: true);
            GC.SuppressFinalize(this);
        }

        /// <summary>
        /// Performs test clean-up, releasing any persona users/clients held by this instance. The shared base client and user pool service passed to the constructor are not owned by the factory and must be disposed separately once, after every factory instance sharing them has been disposed.
        /// </summary>
        /// <param name="disposing">Disposing.</param>
        protected virtual void Dispose(bool disposing)
        {
            if (!this.disposedValue)
            {
                if (disposing)
                {
                    foreach (var kvp in this.personaUsernames.Where(kvp => !this.appUserPersonaKeys.Contains(kvp.Key)))
                    {
                        this.userPoolService.ReleaseAsync(kvp.Value).GetAwaiter().GetResult();
                    }

                    this.personaUsernames.Clear();
                    this.appUserPersonaKeys.Clear();

                    foreach (var client in this.personaClients.Values)
                    {
                        client.Dispose();
                    }

                    this.personaClients.Clear();
                }

                this.disposedValue = true;
            }
        }

        private static void OptimiseThreads()
        {
            ThreadPool.SetMinThreads(100, 100);
        }

        private static void OptimiseConnections()
        {
            System.Net.ServicePointManager.DefaultConnectionLimit = 65000;
            System.Net.ServicePointManager.Expect100Continue = false;
            System.Net.ServicePointManager.UseNagleAlgorithm = false;
        }
    }
}