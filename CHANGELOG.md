# Changelog

All notable changes to this project will be documented in this file.

## [1.2.0] - 2026-12-22

### Added

- Documentation for `posts` in the analytics response: views, reach, likes, comments, shares, saves and clicks, in total and per post. A number the network does not give is null.

## [1.1.0] - 2026-12-04

### Added

- Analytics filters: period (`from` / `to`), networks and several channels at once.
- Channel `external_id` (username or id on the network) and `account` (the connected account of a destination).

### Changed

- A destination channel's `title` is now its own name instead of "account / destination".

## [1.0.0] - 2026-12-03

### Added

- Initial release of the official Postia C# (.NET 8) SDK (`Postia.PostiaClient`) built on `System.Net.Http` and `System.Text.Json` with zero external dependencies.
- Full coverage of all 22 Postia OpenAPI 3.1 endpoints:
  - **Account**: `GetMeAsync`, `ListChannelsAsync`
  - **Posts**: `ListPostsAsync`, `CreatePostAsync`, `GetPostAsync`, `UpdatePostAsync`, `DeletePostAsync`, `PublishPostAsync`, `SchedulePostAsync`
  - **Media**: `StartUploadAsync`, `CompleteUploadAsync`, `AddMediaFromUrlAsync`
  - **Analytics**: `GetAnalyticsAsync`
  - **Webhooks**: `ListWebhooksAsync`, `CreateWebhookAsync`, `GetWebhookAsync`, `UpdateWebhookAsync`, `DeleteWebhookAsync`, `RotateWebhookSecretAsync`, `TestWebhookAsync`, `ListWebhookDeliveriesAsync`, `RedeliverWebhookAsync`
- Bearer token authentication via `apiKey`.
- `Idempotency-Key` header support on mutating requests.
- RFC 9457 `application/problem+json` error handling via `PostiaException` (`Status`, `Type`, `Title`, `Detail`, `RequestId`, `RetryAfter`, `Errors`).
