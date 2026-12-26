using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace DeskMate.Core;

/// <summary>Sends requests to an AI service. Replaced by a fake in tests.</summary>
public interface IHttpSender
{
    Task<(int Status, byte[] Body)> Send(HttpRequestMessage request, TimeSpan timeout, CancellationToken stop);
}

public sealed class HttpSender : IHttpSender
{
    private const int MaximumAnswer = 48 * 1024 * 1024;
    // Redirects are refused: a photo and a key go only to the address the person agreed to.
    private static readonly HttpClient Client = new(new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false, PooledConnectionLifetime = TimeSpan.FromMinutes(5) })
    {
        Timeout = Timeout.InfiniteTimeSpan, MaxResponseContentBufferSize = MaximumAnswer,
    };

    public async Task<(int Status, byte[] Body)> Send(HttpRequestMessage request, TimeSpan timeout, CancellationToken stop)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(stop);
        limit.CancelAfter(timeout);
        try
        {
            using var r = await Client.SendAsync(request, limit.Token).ConfigureAwait(false);
            return ((int)r.StatusCode, await r.Content.ReadAsByteArrayAsync(limit.Token).ConfigureAwait(false));
        }
        catch (OperationCanceledException) when (!stop.IsCancellationRequested) { throw new HttpRequestException("The service took too long to answer."); }
    }
}

internal static class ServiceAnswers
{
    /// <summary>The service's own explanation, shortened. Never contains the request.</summary>
    public static GenerationException Error(string service, byte[] body, int status)
    {
        string? m = null;
        try { m = (string?)JsonNode.Parse(body)?["error"]?["message"]; }
        catch (Exception e) when (e is JsonException or InvalidOperationException or FormatException) { }
        m = string.IsNullOrWhiteSpace(m) ? "no details" : m.ReplaceLineEndings(" ");
        return GenerationException.Service(service, status, m.Length > 300 ? m[..300] + "…" : m);
    }
}

/// <summary>Asks Claude to describe hairstyle, clothes and colours. Optional; the photo leaves the PC only when this is on.</summary>
public sealed class ClaudeAppearanceService(IHttpSender http, string key, string model)
{
    public const string Host = "api.anthropic.com";

    private sealed record Answer(bool Person_visible, string Skin_hex, string Hair_hex, string Top_hex, string Bottom_hex, string Shoes_hex, string Accent_hex,
        HairStyle Hair_style, Outfit Outfit, bool Glasses, bool Beard, bool Bottom_visible);

    private const string Prompt = """
        This photo will be turned into a small cartoon desktop character. Describe only what is visible about the main person's look, so that the character resembles them. Do not identify the person.
        Give colours as #RRGGBB, corrected for the photo's lighting, as they would look in neutral daylight. For anything not visible, choose a plausible neutral colour that goes with the rest.
        Pick the closest hair_style: bald, buzz, short, messy (tousled or spiky), swept (side part or long fringe), curly, bob (chin length), long, ponytail.
        Pick the closest outfit: hoodie, tee (T-shirt or shirt with trousers), jacket (open jacket, blazer or cardigan), dress (dress or skirt), shorts.
        accent is a small detail such as a print, drawstring or the shirt under a jacket.
        If no person is visible, set person_visible to false.
        """;

    private static JsonObject Schema()
    {
        static JsonObject Color() => new() { ["type"] = "string", ["description"] = "#RRGGBB" };
        static JsonObject Flag() => new() { ["type"] = "boolean" };
        static JsonObject Choice<T>() where T : struct, Enum => new() { ["type"] = "string", ["enum"] = new JsonArray([.. Enum.GetNames<T>().Select(n => (JsonNode)Json.CamelCase(n))]) };
        var p = new JsonObject
        {
            ["person_visible"] = Flag(), ["skin_hex"] = Color(), ["hair_hex"] = Color(), ["top_hex"] = Color(), ["bottom_hex"] = Color(), ["shoes_hex"] = Color(), ["accent_hex"] = Color(),
            ["hair_style"] = Choice<HairStyle>(), ["outfit"] = Choice<Outfit>(), ["glasses"] = Flag(), ["beard"] = Flag(), ["bottom_visible"] = Flag(),
        };
        return new() { ["type"] = "object", ["properties"] = p, ["required"] = new JsonArray([.. p.Select(x => (JsonNode)x.Key)]), ["additionalProperties"] = false };
    }

    internal HttpRequestMessage Request(byte[] jpeg)
    {
        var body = new JsonObject
        {
            ["model"] = model, ["max_tokens"] = 16000, ["fallbacks"] = "default",
            ["output_config"] = new JsonObject { ["effort"] = "low", ["format"] = new JsonObject { ["type"] = "json_schema", ["schema"] = Schema() } },
            ["messages"] = new JsonArray(new JsonObject
            {
                ["role"] = "user",
                ["content"] = new JsonArray(
                    new JsonObject { ["type"] = "image", ["source"] = new JsonObject { ["type"] = "base64", ["media_type"] = "image/jpeg", ["data"] = Convert.ToBase64String(jpeg) } },
                    new JsonObject { ["type"] = "text", ["text"] = Prompt }),
            }),
        };
        var r = new HttpRequestMessage(HttpMethod.Post, $"https://{Host}/v1/messages") { Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json") };
        r.Headers.TryAddWithoutValidation("x-api-key", key);
        r.Headers.Add("anthropic-version", "2026-10-21");
        r.Headers.Add("anthropic-beta", "server-side-fallback-2026-07-01");
        return r;
    }

    public async Task<PhotoReading> Read(byte[] jpeg, CancellationToken stop)
    {
        if (key.Length == 0) throw GenerationException.MissingKey("Claude");
        using var request = Request(jpeg);
        var (status, body) = await http.Send(request, TimeSpan.FromSeconds(120), stop).ConfigureAwait(false);
        return status == 200 ? Parse(body) : throw ServiceAnswers.Error("Claude", body, status);
    }

    internal static PhotoReading Parse(byte[] body)
    {
        Answer? a;
        try
        {
            var o = JsonNode.Parse(body);
            // The stop reason comes first: a declined or cut off answer can still contain text.
            var reason = (string?)o?["stop_reason"];
            if (reason == "refusal") throw GenerationException.Declined("Claude");
            if (reason != "end_turn") throw GenerationException.BadResponse("Claude");
            var text = string.Concat(o!["content"]!.AsArray().Where(c => (string?)c?["type"] == "text").Select(c => (string?)c!["text"]));
            a = JsonSerializer.Deserialize<Answer>(text, AnswerOptions);
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or FormatException or NullReferenceException) { throw GenerationException.BadResponse("Claude"); }
        if (a is null) throw GenerationException.BadResponse("Claude");
        if (!a.Person_visible) throw GenerationException.NoFace();
        static Rgb Color(string s) => Rgb.Parse(s) ?? throw GenerationException.BadResponse("Claude");
        return new(new Appearance
        {
            Skin = Color(a.Skin_hex), Hair = Color(a.Hair_hex), Top = Color(a.Top_hex), Bottom = Color(a.Bottom_hex), Shoes = Color(a.Shoes_hex), Accent = Color(a.Accent_hex),
            HairStyle = a.Hair_style, Outfit = a.Outfit, Glasses = a.Glasses, Beard = a.Beard,
        }, ReadingSource.Claude, a.Bottom_visible ? [] : ["The photo does not show the legs, so their colour is a guess."]);
    }
    private static readonly JsonSerializerOptions AnswerOptions = new(Json.Options) { RespectRequiredConstructorParameters = true };
}

/// <summary>
/// Paints a stylised full-body portrait with an image model. Works with OpenAI's images API and with local servers that
/// offer the same endpoint. The portrait is a picture for the review step: animation frames never come from it, they
/// come from the wardrobe.
/// </summary>
public sealed class PortraitService(IHttpSender http, string key, string model, string baseUrl)
{
    private const string Name = "The image service";

    /// <summary>The server that receives the photo, or null when the address may not be used.</summary>
    public string? Host => HostOf(baseUrl);

    /// <summary>The host a key belongs to, or null when the address may not be used.</summary>
    public static string? HostOf(string baseUrl) =>
        Uri.TryCreate(baseUrl.Trim(), UriKind.Absolute, out var u) && u.UserInfo.Length == 0 && (u.Scheme == Uri.UriSchemeHttps || (u.Scheme == Uri.UriSchemeHttp && u.IsLoopback)) ? u.Authority.ToLowerInvariant() : null;

    private static string Prompt(Appearance a)
    {
        var hair = a.HairStyle == HairStyle.Bald ? "no hair" : $"{Json.CamelCase(a.HairStyle.ToString())} hair ({a.Hair.Hex})";
        var extras = string.Concat(a.Glasses ? ", round glasses" : "", a.Beard ? ", a short beard" : "");
        return $"""
            Turn the person in the photo into an original chibi character, as a soft 3D vinyl figure: large head, compact body, big expressive eyes, matte materials, soft light. Full body, standing, facing the viewer, centred. Keep the person's recognisable features: {hair}, skin tone {a.Skin.Hex}{extras}. Clothes: {a.Outfit.Label().ToLowerInvariant()}, top {a.Top.Hex}, bottom {a.Bottom.Hex}, shoes {a.Shoes.Hex}. Transparent background, no text, no logo, no existing cartoon or film character.
            """;
    }

    internal HttpRequestMessage Request(byte[] jpeg, Appearance a)
    {
        if (HostOf(baseUrl) is null) throw GenerationException.Insecure();
        var url = new Uri(baseUrl.Trim().TrimEnd('/') + "/images/edits");
        if (key.Length == 0 && !url.IsLoopback) throw GenerationException.MissingKey("image generation");
        var body = new JsonObject
        {
            ["model"] = model, ["prompt"] = Prompt(a), ["images"] = new JsonArray(new JsonObject { ["image_url"] = "data:image/jpeg;base64," + Convert.ToBase64String(jpeg) }),
            ["background"] = "transparent", ["output_format"] = "png", ["size"] = "1024x1536", ["quality"] = "medium",
        };
        var r = new HttpRequestMessage(HttpMethod.Post, url) { Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json") };
        if (key.Length > 0) r.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
        return r;
    }

    /// <summary>Returns the image file as sent by the service. It still has to be decoded and checked.</summary>
    public async Task<byte[]> Paint(byte[] jpeg, Appearance a, CancellationToken stop)
    {
        using var request = Request(jpeg, a);
        var (status, body) = await http.Send(request, TimeSpan.FromSeconds(300), stop).ConfigureAwait(false);
        if (status != 200) throw ServiceAnswers.Error(Name, body, status);
        try
        {
            var png = Convert.FromBase64String((string?)JsonNode.Parse(body)?["data"]?[0]?["b64_json"] ?? "");
            if (png.Length > 0) return png;
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or FormatException or ArgumentOutOfRangeException) { }
        throw GenerationException.BadResponse(Name);
    }
}
