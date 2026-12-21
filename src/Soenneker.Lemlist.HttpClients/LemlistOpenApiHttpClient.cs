using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Soenneker.Dtos.HttpClientOptions;
using Soenneker.Extensions.Configuration;
using Soenneker.Lemlist.HttpClients.Abstract;
using Soenneker.Utils.HttpClientCache.Abstract;

namespace Soenneker.Lemlist.HttpClients;

/// <inheritdoc cref="ILemlistOpenApiHttpClient" />
public sealed class LemlistOpenApiHttpClient : ILemlistOpenApiHttpClient
{
    private const string _cacheKeyPrefix = nameof(LemlistOpenApiHttpClient) + ":";
    private readonly string _httpClientCacheKey = string.Create(_cacheKeyPrefix.Length + 32, Guid.NewGuid(), static (buffer, id) =>
    {
        _cacheKeyPrefix.AsSpan().CopyTo(buffer);
        id.TryFormat(buffer[_cacheKeyPrefix.Length..], out _, "N");
    });

    private readonly IHttpClientCache _httpClientCache;
    private readonly IConfiguration _config;

    private static readonly Uri _prodBaseAddress = new("https://api.lemlist.com/api");

    public LemlistOpenApiHttpClient(IHttpClientCache httpClientCache, IConfiguration config)
    {
        _httpClientCache = httpClientCache;
        _config = config;
    }

    public ValueTask<HttpClient> Get(CancellationToken cancellationToken = default)
    {
        return _httpClientCache.Get(_httpClientCacheKey, _config, static config =>
        {
            string? baseUrl = config["Lemlist:ClientBaseUrl"];
            var apiKey = config.GetStringStrict("Lemlist:ApiKey");

            return new HttpClientOptions
            {
                BaseAddress = baseUrl is null ? _prodBaseAddress : new Uri(baseUrl),
                DefaultRequestHeaders = new Dictionary<string, string>
                {
                    {"Authorization", CreateBasicHeader(apiKey)},
                }
            };
        }, cancellationToken);
    }

    private static string CreateBasicHeader(string apiKey)
    {
        const string prefix = "Basic ";
        int byteCount = checked(Encoding.UTF8.GetByteCount(apiKey) + 1);
        int length = checked(prefix.Length + (byteCount + 2) / 3 * 4);
        return string.Create(length, (apiKey, byteCount), static (destination, state) =>
        {
            prefix.AsSpan().CopyTo(destination);
            Span<byte> bytes = state.byteCount <= 256 ? stackalloc byte[state.byteCount] : new byte[state.byteCount];
            try
            {
                ":"u8.CopyTo(bytes);
                Encoding.UTF8.GetBytes(state.apiKey, bytes[1..]);
                Convert.TryToBase64Chars(bytes, destination[prefix.Length..], out _);
            }
            finally
            {
                System.Security.Cryptography.CryptographicOperations.ZeroMemory(bytes);
            }
        });
    }

    public void Dispose()
    {
        _httpClientCache.RemoveSync(_httpClientCacheKey);
    }

    public ValueTask DisposeAsync()
    {
        return _httpClientCache.Remove(_httpClientCacheKey);
    }
}
