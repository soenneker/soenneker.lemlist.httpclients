using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Soenneker.Utils.HttpClientCache;

namespace Soenneker.Lemlist.HttpClients.Tests;

public sealed class ClientConfigurationTests
{
    [Test]
    public async Task CachedClientAndNewProviderUseIndependentSettings(CancellationToken cancellationToken)
    {
        using var cache = new HttpClientCache();
        IConfiguration config = new ConfigurationBuilder().AddInMemoryCollection().Build();
        config["Lemlist:ApiKey"] = "sample";

        await using var first = new LemlistOpenApiHttpClient(cache, config);
        var original = await first.Get(cancellationToken);
        if (original.BaseAddress != new Uri("https://api.lemlist.com/api"))
            throw new InvalidOperationException("Unexpected initial endpoint.");

        config["Lemlist:ClientBaseUrl"] = "https://override.invalid/api/";
        if (!ReferenceEquals(original, await first.Get(cancellationToken)))
            throw new InvalidOperationException("The cached client changed.");

        await using var second = new LemlistOpenApiHttpClient(cache, config);
        var client = await second.Get(cancellationToken);
        if (ReferenceEquals(original, client) || client.BaseAddress != new Uri("https://override.invalid/api/"))
            throw new InvalidOperationException("New provider did not use the configured endpoint.");
    }

    [Test]
    public async Task BasicHeaderPreservesUtf8AcrossBufferSizes(CancellationToken cancellationToken)
    {
        using var cache = new HttpClientCache();
        IConfiguration config = new ConfigurationBuilder().AddInMemoryCollection().Build();
        foreach (int length in new[] { 1, 249, 250, 251, 253, 254, 255, 256, 512 })
        {
            string token = new string('x', length) + "\u00e9";
            config["Lemlist:ApiKey"] = token;
            await using var provider = new LemlistOpenApiHttpClient(cache, config);
            var client = await provider.Get(cancellationToken);
            string expected = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(":" + token));
            if (client.DefaultRequestHeaders.Authorization?.Parameter != expected)
                throw new InvalidOperationException("Incorrect Basic header encoding.");
        }
    }
}
