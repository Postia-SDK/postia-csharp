using System.Linq;
using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Postia;

/// <summary>
/// Client for the Postia API (<see href="https://developers.postia.app/api/"/>).
/// </summary>
public sealed class PostiaClient : IDisposable
{
    /// <summary>Default Postia API base URL.</summary>
    public const string DefaultBaseUrl = "https://pub.postia.app";

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
        PropertyNamingPolicy = null
    };

    private readonly string _apiKey;
    private readonly string _baseUrl;
    private readonly HttpClient _httpClient;
    private readonly bool _ownsHttpClient;

    /// <summary>The normalized base URL used for API requests.</summary>
    public string BaseUrl => _baseUrl;

    /// <summary>
    /// Creates a new <see cref="PostiaClient"/>.
    /// </summary>
    /// <param name="apiKey">Postia API key (<c>pst_live_...</c> or <c>pst_test_...</c>).</param>
    /// <param name="baseUrl">Optional API base URL. Defaults to <see cref="DefaultBaseUrl"/>.</param>
    /// <param name="httpClient">Optional externally managed <see cref="HttpClient"/>.</param>
    public PostiaClient(string apiKey, string? baseUrl = null, HttpClient? httpClient = null)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new ArgumentException("API key must not be blank.", nameof(apiKey));
        }

        var resolvedBaseUrl = string.IsNullOrWhiteSpace(baseUrl)
            ? DefaultBaseUrl
            : baseUrl.Trim().TrimEnd('/');

        if (!Uri.TryCreate(resolvedBaseUrl, UriKind.Absolute, out _))
        {
            throw new ArgumentException("Base URL must be an absolute URI.", nameof(baseUrl));
        }

        _apiKey = apiKey;
        _baseUrl = resolvedBaseUrl;

        if (httpClient is null)
        {
            _httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
            _ownsHttpClient = true;
        }
        else
        {
            _httpClient = httpClient;
            _ownsHttpClient = false;
        }
    }

    // -------------------------------------------------------------------------
    // Account
    // -------------------------------------------------------------------------

    /// <summary>GET /v1/me — Returns the key, its account, rate limits, and credits.</summary>
    public Task<JsonElement> GetMeAsync(CancellationToken cancellationToken = default)
        => SendAsync(HttpMethod.Get, "/v1/me", cancellationToken: cancellationToken);

    /// <summary>GET /v1/channels — Lists channels connected to the key owner's Postia account.</summary>
    public Task<JsonElement> ListChannelsAsync(CancellationToken cancellationToken = default)
        => SendAsync(HttpMethod.Get, "/v1/channels", cancellationToken: cancellationToken);

    // -------------------------------------------------------------------------
    // Posts
    // -------------------------------------------------------------------------

    /// <summary>GET /v1/posts — Lists posts, newest first.</summary>
    public Task<JsonElement> ListPostsAsync(
        int? limit = null,
        string? cursor = null,
        string? status = null,
        string? q = null,
        CancellationToken cancellationToken = default)
    {
        var query = BuildQuery(
            ("limit", limit?.ToString(CultureInfo.InvariantCulture)),
            ("cursor", cursor),
            ("status", status),
            ("q", q));
        return SendAsync(HttpMethod.Get, "/v1/posts", query: query, cancellationToken: cancellationToken);
    }

    /// <summary>POST /v1/posts — Creates a draft, or schedules/publishes a post in one call.</summary>
    public Task<JsonElement> CreatePostAsync(
        object payload,
        string? idempotencyKey = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(payload);
        return SendAsync(HttpMethod.Post, "/v1/posts", body: payload, idempotencyKey: idempotencyKey, cancellationToken: cancellationToken);
    }

    /// <summary>GET /v1/posts/{post_id} — Fetches one post with its media and per-channel results.</summary>
    public Task<JsonElement> GetPostAsync(string postId, CancellationToken cancellationToken = default)
        => SendAsync(HttpMethod.Get, $"/v1/posts/{EncodeSegment(postId, nameof(postId))}", cancellationToken: cancellationToken);

    /// <summary>PATCH /v1/posts/{post_id} — Updates a draft post. Use explicit <c>null</c> values in a dictionary to clear nullable fields.</summary>
    public Task<JsonElement> UpdatePostAsync(
        string postId,
        object payload,
        string? idempotencyKey = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(payload);
        return SendAsync(
            HttpMethod.Patch,
            $"/v1/posts/{EncodeSegment(postId, nameof(postId))}",
            body: payload,
            idempotencyKey: idempotencyKey,
            cancellationToken: cancellationToken);
    }

    /// <summary>DELETE /v1/posts/{post_id} — Deletes a post.</summary>
    public Task<JsonElement> DeletePostAsync(string postId, CancellationToken cancellationToken = default)
        => SendAsync(HttpMethod.Delete, $"/v1/posts/{EncodeSegment(postId, nameof(postId))}", cancellationToken: cancellationToken);

    /// <summary>POST /v1/posts/{post_id}/publish — Publishes a draft post immediately.</summary>
    public Task<JsonElement> PublishPostAsync(
        string postId,
        string? idempotencyKey = null,
        CancellationToken cancellationToken = default)
        => SendAsync(
            HttpMethod.Post,
            $"/v1/posts/{EncodeSegment(postId, nameof(postId))}/publish",
            idempotencyKey: idempotencyKey,
            cancellationToken: cancellationToken);

    /// <summary>POST /v1/posts/{post_id}/schedule — Schedules a draft post for an ISO 8601 instant.</summary>
    public Task<JsonElement> SchedulePostAsync(
        string postId,
        string scheduleAt,
        string? idempotencyKey = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(scheduleAt))
        {
            throw new ArgumentException("scheduleAt must not be blank.", nameof(scheduleAt));
        }

        return SendAsync(
            HttpMethod.Post,
            $"/v1/posts/{EncodeSegment(postId, nameof(postId))}/schedule",
            body: new Dictionary<string, object?> { ["schedule_at"] = scheduleAt },
            idempotencyKey: idempotencyKey,
            cancellationToken: cancellationToken);
    }

    /// <summary>POST /v1/posts/{post_id}/schedule — Schedules a draft post for a <see cref="DateTimeOffset"/>.</summary>
    public Task<JsonElement> SchedulePostAsync(
        string postId,
        DateTimeOffset scheduleAt,
        string? idempotencyKey = null,
        CancellationToken cancellationToken = default)
        => SchedulePostAsync(postId, scheduleAt.ToString("O", CultureInfo.InvariantCulture), idempotencyKey, cancellationToken);

    // -------------------------------------------------------------------------
    // Media
    // -------------------------------------------------------------------------

    /// <summary>POST /v1/media/uploads — Requests a presigned URL to upload a file to a post.</summary>
    public Task<JsonElement> StartUploadAsync(
        string postId,
        string fileName,
        long? byteSize = null,
        string? @as = null,
        string? idempotencyKey = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(postId))
        {
            throw new ArgumentException("postId must not be blank.", nameof(postId));
        }
        if (string.IsNullOrWhiteSpace(fileName))
        {
            throw new ArgumentException("fileName must not be blank.", nameof(fileName));
        }

        var body = new Dictionary<string, object?>
        {
            ["post_id"] = postId,
            ["file_name"] = fileName
        };
        if (byteSize.HasValue) body["byte_size"] = byteSize.Value;
        if (@as is not null) body["as"] = @as;

        return SendAsync(HttpMethod.Post, "/v1/media/uploads", body: body, idempotencyKey: idempotencyKey, cancellationToken: cancellationToken);
    }

    /// <summary>POST /v1/media/uploads/{upload_id}/complete — Attaches an uploaded file to its post.</summary>
    public Task<JsonElement> CompleteUploadAsync(
        string uploadId,
        string postId,
        string? @as = null,
        string? alt = null,
        string? fileName = null,
        string? idempotencyKey = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(postId))
        {
            throw new ArgumentException("postId must not be blank.", nameof(postId));
        }

        var body = new Dictionary<string, object?> { ["post_id"] = postId };
        if (@as is not null) body["as"] = @as;
        if (alt is not null) body["alt"] = alt;
        if (fileName is not null) body["file_name"] = fileName;

        return SendAsync(
            HttpMethod.Post,
            $"/v1/media/uploads/{EncodeSegment(uploadId, nameof(uploadId))}/complete",
            body: body,
            idempotencyKey: idempotencyKey,
            cancellationToken: cancellationToken);
    }

    /// <summary>POST /v1/media/from_url — Attaches a file downloaded by Postia from a public HTTPS URL.</summary>
    public Task<JsonElement> AddMediaFromUrlAsync(
        string postId,
        string url,
        string? alt = null,
        string? idempotencyKey = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(postId))
        {
            throw new ArgumentException("postId must not be blank.", nameof(postId));
        }
        if (string.IsNullOrWhiteSpace(url))
        {
            throw new ArgumentException("url must not be blank.", nameof(url));
        }

        var body = new Dictionary<string, object?>
        {
            ["post_id"] = postId,
            ["url"] = url
        };
        if (alt is not null) body["alt"] = alt;

        return SendAsync(HttpMethod.Post, "/v1/media/from_url", body: body, idempotencyKey: idempotencyKey, cancellationToken: cancellationToken);
    }

    // -------------------------------------------------------------------------
    // Analytics
    // -------------------------------------------------------------------------

    /// <summary>GET /v1/analytics — Fetches publishing results, audience series and post numbers (<c>posts</c>: views, reach, likes, comments, shares, saves and clicks, null when the network does not give a number).</summary>
    public Task<JsonElement> GetAnalyticsAsync(
        int? days = null,
        string? channelId = null,
        CancellationToken cancellationToken = default,
        IEnumerable<string>? channelIds = null,
        IEnumerable<string>? networks = null,
        DateTimeOffset? from = null,
        DateTimeOffset? to = null)
    {
        var ids = (channelId is null ? Enumerable.Empty<string>() : new[] { channelId })
            .Concat(channelIds ?? Enumerable.Empty<string>()).ToList();
        var nets = networks?.ToList();
        var query = BuildQuery(
            ("days", days?.ToString(CultureInfo.InvariantCulture)),
            ("channel_id", ids.Count > 0 ? string.Join(",", ids) : null),
            ("network", nets is { Count: > 0 } ? string.Join(",", nets) : null),
            ("from", from?.ToString("o", CultureInfo.InvariantCulture)),
            ("to", to?.ToString("o", CultureInfo.InvariantCulture)));
        return SendAsync(HttpMethod.Get, "/v1/analytics", query: query, cancellationToken: cancellationToken);
    }

    // -------------------------------------------------------------------------
    // Webhooks
    // -------------------------------------------------------------------------

    /// <summary>GET /v1/webhooks — Lists webhook endpoints.</summary>
    public Task<JsonElement> ListWebhooksAsync(CancellationToken cancellationToken = default)
        => SendAsync(HttpMethod.Get, "/v1/webhooks", cancellationToken: cancellationToken);

    /// <summary>POST /v1/webhooks — Creates a webhook endpoint. Returns the signing secret once.</summary>
    public Task<JsonElement> CreateWebhookAsync(
        string url,
        IEnumerable<string> events,
        string? idempotencyKey = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            throw new ArgumentException("url must not be blank.", nameof(url));
        }
        ArgumentNullException.ThrowIfNull(events);

        var body = new Dictionary<string, object?>
        {
            ["url"] = url,
            ["events"] = events.ToArray()
        };
        return SendAsync(HttpMethod.Post, "/v1/webhooks", body: body, idempotencyKey: idempotencyKey, cancellationToken: cancellationToken);
    }

    /// <summary>GET /v1/webhooks/{webhook_id} — Fetches one webhook endpoint.</summary>
    public Task<JsonElement> GetWebhookAsync(string webhookId, CancellationToken cancellationToken = default)
        => SendAsync(HttpMethod.Get, $"/v1/webhooks/{EncodeSegment(webhookId, nameof(webhookId))}", cancellationToken: cancellationToken);

    /// <summary>PATCH /v1/webhooks/{webhook_id} — Updates a webhook endpoint using a custom payload.</summary>
    public Task<JsonElement> UpdateWebhookAsync(
        string webhookId,
        object payload,
        string? idempotencyKey = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(payload);
        return SendAsync(
            HttpMethod.Patch,
            $"/v1/webhooks/{EncodeSegment(webhookId, nameof(webhookId))}",
            body: payload,
            idempotencyKey: idempotencyKey,
            cancellationToken: cancellationToken);
    }

    /// <summary>PATCH /v1/webhooks/{webhook_id} — Updates a webhook endpoint URL, subscribed events, or active flag.</summary>
    public Task<JsonElement> UpdateWebhookAsync(
        string webhookId,
        string? url = null,
        IEnumerable<string>? events = null,
        bool? active = null,
        string? idempotencyKey = null,
        CancellationToken cancellationToken = default)
    {
        var body = new Dictionary<string, object?>();
        if (url is not null) body["url"] = url;
        if (events is not null) body["events"] = events.ToArray();
        if (active.HasValue) body["active"] = active.Value;

        return UpdateWebhookAsync(webhookId, (object)body, idempotencyKey, cancellationToken);
    }

    /// <summary>DELETE /v1/webhooks/{webhook_id} — Deletes a webhook endpoint and its delivery history.</summary>
    public Task<JsonElement> DeleteWebhookAsync(string webhookId, CancellationToken cancellationToken = default)
        => SendAsync(HttpMethod.Delete, $"/v1/webhooks/{EncodeSegment(webhookId, nameof(webhookId))}", cancellationToken: cancellationToken);

    /// <summary>POST /v1/webhooks/{webhook_id}/rotate_secret — Generates a new signing secret.</summary>
    public Task<JsonElement> RotateWebhookSecretAsync(
        string webhookId,
        string? idempotencyKey = null,
        CancellationToken cancellationToken = default)
        => SendAsync(
            HttpMethod.Post,
            $"/v1/webhooks/{EncodeSegment(webhookId, nameof(webhookId))}/rotate_secret",
            idempotencyKey: idempotencyKey,
            cancellationToken: cancellationToken);

    /// <summary>POST /v1/webhooks/{webhook_id}/test — Queues a <c>ping</c> webhook delivery.</summary>
    public Task<JsonElement> TestWebhookAsync(
        string webhookId,
        string? idempotencyKey = null,
        CancellationToken cancellationToken = default)
        => SendAsync(
            HttpMethod.Post,
            $"/v1/webhooks/{EncodeSegment(webhookId, nameof(webhookId))}/test",
            idempotencyKey: idempotencyKey,
            cancellationToken: cancellationToken);

    /// <summary>GET /v1/webhooks/{webhook_id}/deliveries — Lists recent webhook deliveries, newest first.</summary>
    public Task<JsonElement> ListWebhookDeliveriesAsync(
        string webhookId,
        int? limit = null,
        string? cursor = null,
        CancellationToken cancellationToken = default)
    {
        var query = BuildQuery(
            ("limit", limit?.ToString(CultureInfo.InvariantCulture)),
            ("cursor", cursor));
        return SendAsync(
            HttpMethod.Get,
            $"/v1/webhooks/{EncodeSegment(webhookId, nameof(webhookId))}/deliveries",
            query: query,
            cancellationToken: cancellationToken);
    }

    /// <summary>POST /v1/webhooks/{webhook_id}/deliveries/{delivery_id}/redeliver — Re-queues an earlier webhook delivery.</summary>
    public Task<JsonElement> RedeliverWebhookAsync(
        string webhookId,
        string deliveryId,
        string? idempotencyKey = null,
        CancellationToken cancellationToken = default)
        => SendAsync(
            HttpMethod.Post,
            $"/v1/webhooks/{EncodeSegment(webhookId, nameof(webhookId))}/deliveries/{EncodeSegment(deliveryId, nameof(deliveryId))}/redeliver",
            idempotencyKey: idempotencyKey,
            cancellationToken: cancellationToken);

    /// <inheritdoc />
    public void Dispose()
    {
        if (_ownsHttpClient)
        {
            _httpClient.Dispose();
        }
    }

    // -------------------------------------------------------------------------
    // Internals
    // -------------------------------------------------------------------------

    private async Task<JsonElement> SendAsync(
        HttpMethod method,
        string path,
        string? query = null,
        object? body = null,
        string? idempotencyKey = null,
        CancellationToken cancellationToken = default)
    {
        var requestUri = string.IsNullOrEmpty(query)
            ? $"{_baseUrl}{path}"
            : $"{_baseUrl}{path}?{query}";

        using var request = new HttpRequestMessage(method, requestUri);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/problem+json"));
        request.Headers.UserAgent.ParseAdd("postia-csharp/1.2.0");

        if (!string.IsNullOrEmpty(idempotencyKey) &&
            (method == HttpMethod.Post || method == HttpMethod.Patch))
        {
            request.Headers.TryAddWithoutValidation("Idempotency-Key", idempotencyKey);
        }

        if (body is not null)
        {
            var json = body is string rawJson
                ? rawJson
                : JsonSerializer.Serialize(body, SerializerOptions);
            request.Content = new StringContent(json, Encoding.UTF8, "application/json");
        }

        using var response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
        var rawBody = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);

        if (response.IsSuccessStatusCode)
        {
            if (string.IsNullOrWhiteSpace(rawBody))
            {
                using var emptyDoc = JsonDocument.Parse("{}");
                return emptyDoc.RootElement.Clone();
            }

            using var doc = JsonDocument.Parse(rawBody);
            return doc.RootElement.Clone();
        }

        throw ParseException((int)response.StatusCode, response, rawBody);
    }

    private static PostiaException ParseException(int statusCode, HttpResponseMessage response, string rawBody)
    {
        int? retryAfter = null;
        if (response.Headers.TryGetValues("Retry-After", out var retryValues))
        {
            var first = retryValues.FirstOrDefault();
            if (int.TryParse(first, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedRetry))
            {
                retryAfter = parsedRetry;
            }
        }

        string? headerRequestId = null;
        if (response.Headers.TryGetValues("X-Request-Id", out var reqIdValues))
        {
            headerRequestId = reqIdValues.FirstOrDefault();
        }

        if (!string.IsNullOrWhiteSpace(rawBody))
        {
            try
            {
                using var doc = JsonDocument.Parse(rawBody);
                var root = doc.RootElement;
                if (root.ValueKind == JsonValueKind.Object)
                {
                    var status = root.TryGetProperty("status", out var statusEl) && statusEl.ValueKind == JsonValueKind.Number
                        ? statusEl.GetInt32()
                        : statusCode;
                    var type = GetString(root, "type");
                    var title = GetString(root, "title");
                    var detail = GetString(root, "detail");
                    var requestId = GetString(root, "request_id") ?? headerRequestId;
                    var errors = ParseErrors(root);

                    return new PostiaException(
                        status: status,
                        type: type,
                        title: title,
                        detail: detail,
                        requestId: requestId,
                        errors: errors,
                        retryAfter: retryAfter,
                        rawBody: rawBody);
                }
            }
            catch (JsonException)
            {
                // Fall back to plain HTTP error below.
            }
        }

        return new PostiaException(
            status: statusCode,
            title: response.ReasonPhrase,
            detail: string.IsNullOrWhiteSpace(rawBody) ? null : rawBody,
            requestId: headerRequestId,
            retryAfter: retryAfter,
            rawBody: rawBody);
    }

    private static IReadOnlyList<PostiaFieldError> ParseErrors(JsonElement root)
    {
        if (!root.TryGetProperty("errors", out var errorsEl) || errorsEl.ValueKind != JsonValueKind.Array)
        {
            return Array.Empty<PostiaFieldError>();
        }

        var list = new List<PostiaFieldError>();
        foreach (var item in errorsEl.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.Object)
            {
                var field = GetString(item, "field") ?? string.Empty;
                var message = GetString(item, "message") ?? string.Empty;
                list.Add(new PostiaFieldError(field, message));
            }
        }

        return list;
    }

    private static string? GetString(JsonElement obj, string propertyName)
        => obj.TryGetProperty(propertyName, out var el) && el.ValueKind == JsonValueKind.String
            ? el.GetString()
            : null;

    private static string EncodeSegment(string value, string paramName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException($"{paramName} must not be blank.", paramName);
        }

        return Uri.EscapeDataString(value);
    }

    private static string? BuildQuery(params (string Key, string? Value)[] pairs)
    {
        var parts = new List<string>();
        foreach (var (key, value) in pairs)
        {
            if (value is not null)
            {
                parts.Add($"{Uri.EscapeDataString(key)}={Uri.EscapeDataString(value)}");
            }
        }

        return parts.Count == 0 ? null : string.Join("&", parts);
    }
}
