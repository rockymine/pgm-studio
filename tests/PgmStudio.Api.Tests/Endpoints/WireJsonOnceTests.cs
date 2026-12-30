using System.Text.Json;
using PgmStudio.Api.Endpoints;

namespace PgmStudio.Api.Tests;

/// <summary>The serializer options a process shares are written once, however many hosts start.</summary>
public sealed class WireJsonOnceTests
{
    [Test]
    public async Task Configuring_the_same_options_again_adds_nothing()
    {
        var options = new JsonSerializerOptions();

        Parallel.For(0, 64, _ => WireJson.Configure(options));

        await Assert.That(options.Converters.Count).IsEqualTo(1);
    }
}
