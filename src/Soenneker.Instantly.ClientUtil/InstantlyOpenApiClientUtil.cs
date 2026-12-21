using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Kiota.Abstractions.Authentication;
using Microsoft.Kiota.Http.HttpClientLibrary;
using Soenneker.Extensions.Configuration;
using Soenneker.Extensions.ValueTask;
using Soenneker.HttpClients.LoggingHandler;
using Soenneker.Instantly.Client.Abstract;
using Soenneker.Instantly.ClientUtil.Abstract;
using Soenneker.Instantly.OpenApiClient;
using Soenneker.Utils.AsyncSingleton;
using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;

namespace Soenneker.Instantly.ClientUtil;

/// <inheritdoc cref="IInstantlyOpenApiClientUtil" />
public sealed class InstantlyOpenApiClientUtil : IInstantlyOpenApiClientUtil, IDisposable, IAsyncDisposable
{
    private static readonly AnonymousAuthenticationProvider _authenticationProvider = new();
    private readonly AsyncSingleton<InstantlyOpenApiClient> _client;

    private readonly IInstantlyClient _httpClientUtil;
    private readonly IConfiguration _configuration;
    private readonly ILogger<InstantlyOpenApiClientUtil> _logger;

    private HttpClient? _ownedHttpClient;

    public InstantlyOpenApiClientUtil(IInstantlyClient httpClientUtil, IConfiguration configuration, ILogger<InstantlyOpenApiClientUtil> logger)
    {
        _httpClientUtil = httpClientUtil;
        _configuration = configuration;
        _logger = logger;

        _client = new AsyncSingleton<InstantlyOpenApiClient>(this,
            static (state, token) => ((InstantlyOpenApiClientUtil)state).CreateClient(token));
    }

    private async ValueTask<InstantlyOpenApiClient> CreateClient(CancellationToken token)
    {
        var logging = _configuration.GetValue<bool>("Instantly:RequestResponseLogging");
        var apiKey = _configuration.GetStringStrict("Instantly:ApiKey");

        HttpClient httpClient;
        if (logging)
        {
            var authorization = new AuthenticationHeaderValue("Bearer", apiKey);
            var loggingHandler = new HttpClientLoggingHandler(_logger, new HttpClientLoggingOptions
            {
                LogLevel = LogLevel.Debug
            })
            {
                InnerHandler = new HttpClientHandler()
            };

            httpClient = new HttpClient(loggingHandler);
            httpClient.DefaultRequestHeaders.Authorization = authorization;
            _ownedHttpClient = httpClient;
        }
        else
        {
            httpClient = await _httpClientUtil.Get(token).NoSync();
        }

        var requestAdapter = new HttpClientRequestAdapter(_authenticationProvider, httpClient: httpClient);

        return new InstantlyOpenApiClient(requestAdapter);
    }

    public ValueTask<InstantlyOpenApiClient> Get(CancellationToken cancellationToken = default) => _client.Get(cancellationToken);

    public void Dispose()
    {
        _client.Dispose();

        _ownedHttpClient?.Dispose();
    }

    public async ValueTask DisposeAsync()
    {
        await _client.DisposeAsync().ConfigureAwait(false);

        _ownedHttpClient?.Dispose();
    }
}
