using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using PgmStudio.Api.Services;
using PgmStudio.Render.Image;

namespace PgmStudio.Api.Tests.Endpoints;

/// <summary>A picture drawn while a head's skin is missing is not kept as a file.</summary>
[NotInParallel("api-db")]
public sealed class LackingSkinTests
{
    private const string Hash = "925c3eb1503bffe5f7437d71e0019a8d78ecdd8eb70227de6936f298ff340cec";

    private const string Layout = """
        {"layers":[{"base_y":0,"layout":{
           "shapes":[{"id":"s1","type":"rectangle","operation":"add",
                      "min_x":-20,"max_x":20,"min_z":-20,"max_z":20,"floor":8,"height":12}],
           "groups":[{"id":"i","name":"I","shapeIds":["s1"]}]}}]}
        """;

    private sealed class Missing : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
    }

    [Test]
    [Arguments("render/eye?look=0,0&from=0,40")]
    [Arguments("render/picture")]
    public async Task A_picture_is_kept_only_once_its_skins_are_there(string route)
    {
        await ApiTestFactory.ResetSchemaAsync();
        await using var host = TexturedFactory.Shared.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddHttpClient<MojangClient>().ConfigurePrimaryHttpMessageHandler(() => new Missing())));
        using var client = host.CreateClient();
        var made = await client.PutAsJsonAsync("/api/map/skinless/source", new
        {
            layout = JsonDocument.Parse(Layout).RootElement,
            intent = JsonDocument.Parse($$$"""{"symmetry":{"mode":"rot_180","centerX":0,"centerZ":0},"meta":{"name":"Skinless","authors":[],"contributors":[]},"observer":{"x":0,"z":0,"head":"{{{Hash}}}"}}""").RootElement,
            name = "Skinless",
        });
        await Assert.That(made.IsSuccessStatusCode).IsTrue().Because(await made.Content.ReadAsStringAsync());

        var without = await client.GetAsync($"/api/map/skinless/{route}");
        await Assert.That(without.StatusCode).IsEqualTo(HttpStatusCode.OK).Because(await without.Content.ReadAsStringAsync());
        await Assert.That(without.Headers.ETag).IsNull();

        var (set, _) = await host.Services.GetRequiredService<BlockTextureStore>().GetAsync(CancellationToken.None);
        set!.Skins[Hash] = PngReader.Decode(PngWriter.Encode(64, 64, Enumerable.Repeat((byte)200, 64 * 64 * 3).ToArray()));
        var with = await client.GetAsync($"/api/map/skinless/{route}");

        await Assert.That(with.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(with.Headers.ETag).IsNotNull();
    }
}
