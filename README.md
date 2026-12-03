# Postia C# (.NET 8) SDK

[![Official Postia SDK](https://img.shields.io/badge/Postia-Official%20SDK-000000?style=flat-square)](https://developers.postia.app/)

Official .NET 8 client for the [Postia API](https://developers.postia.app/api/) built on `System.Net.Http` and `System.Text.Json` with zero external dependencies.

## Requirements

- .NET 8.0 or higher

## Installation

Reference the project or build a NuGet package:

```bash
dotnet build -c Release
dotnet pack -c Release
```

## Quick Start

```csharp
using Postia;

using var client = new PostiaClient(
    apiKey: Environment.GetEnvironmentVariable("POSTIA_API_KEY")!,
    baseUrl: "https://pub.postia.app" // optional, default
);

// Check caller and credits
var me = await client.GetMeAsync();
Console.WriteLine($"Credits: {me.GetProperty("credits").GetInt32()}");

// List connected channels
var channels = await client.ListChannelsAsync();
var channelId = channels.GetProperty("data")[0].GetProperty("channel_id").GetString()!;

// Create and schedule a post with an idempotency key
var post = await client.CreatePostAsync(
    new
    {
        text = "Hello from C#!",
        channel_ids = new[] { channelId },
        schedule_at = "2026-12-24T09:00:00Z"
    },
    idempotencyKey: "post-hello-1"
);
Console.WriteLine($"Post ID: {post.GetProperty("post_id").GetString()}");

// Clear a nullable field on a draft using explicit null
await client.UpdatePostAsync(
    post.GetProperty("post_id").GetString()!,
    new Dictionary<string, object?> { ["title"] = null }
);
```

## Error Handling

All non-2xx responses throw `PostiaException` parsed from RFC 9457 `application/problem+json`:

```csharp
try
{
    await client.CreatePostAsync(new { text = "" });
}
catch (PostiaException ex)
{
    Console.Error.WriteLine($"[{ex.Status}] {ex.Title} (request_id: {ex.RequestId})");
    foreach (var error in ex.Errors)
    {
        Console.Error.WriteLine($"  {error.Field}: {error.Message}");
    }
}
```

## Endpoints Covered

- **Account**: `GetMeAsync`, `ListChannelsAsync`
- **Posts**: `ListPostsAsync`, `CreatePostAsync`, `GetPostAsync`, `UpdatePostAsync`, `DeletePostAsync`, `PublishPostAsync`, `SchedulePostAsync`
- **Media**: `StartUploadAsync`, `CompleteUploadAsync`, `AddMediaFromUrlAsync`
- **Analytics**: `GetAnalyticsAsync`
- **Webhooks**: `ListWebhooksAsync`, `CreateWebhookAsync`, `GetWebhookAsync`, `UpdateWebhookAsync`, `DeleteWebhookAsync`, `RotateWebhookSecretAsync`, `TestWebhookAsync`, `ListWebhookDeliveriesAsync`, `RedeliverWebhookAsync`

## License

MIT
