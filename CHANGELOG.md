# Changelog

All notable changes to this plugin are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the plugin follows
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [1.4.0] - 2026-12-02

### Added

- Multi-currency. `AcceptsCurrency` accepts every currency Paddle lists as supported (the 25 of the `currency` setting), and a payment is created in the invoice currency the host sends in `PaymentInstruction.Currency`. The `currency` setting is only the fallback when the host sends none. A currency the plugin does not charge in is refused before anything is created at Paddle.
- Failure reasons. The latest payment attempt's `payments[].error_code` is mapped to the SDK's fixed `PaymentFailureReason` and returned in `GatewayPaymentStatus.FailureReason` on a declined (`canceled`) or pending transaction, so the host can tell the client why in their own language. Paddle's own code never reaches the client. The mapping is in the README.

### Changed

- A paid answer is checked against the transaction's own `currency_code`, which must be a currency this plugin charges in, and that currency is reported to the host, which refuses any currency other than the invoice's. Before, the answer had to be in the configured currency.
- `past_due` is documented as pending: no money was taken and Paddle may still collect it, so it is neither paid nor final; a failed attempt on it carries its reason.
- Built on Hostpanel.Sdk 3.19.0, so the minimum host version is 0.12.0.

## [1.3.2] - 2026-11-25

### Fixed

- The minimum host version is 0.10.0, the first Hostpanel that ships Hostpanel.Sdk 3.11.0, so the marketplace accepts the package.

## [1.3.1] - 2026-11-25

### Changed

- The listing icon is now the brand's official square app icon instead of a wide wordmark, so it stays readable at small sizes and on dark backgrounds.

## [1.3.0] - 2026-11-21

### Added

- Paddle notifications. The plugin declares the `endpoints` capability and serves `POST /webhook` under `/api/plugins/paddle/callback/`. A delivery is accepted only when its `Paddle-Signature` header verifies against the new optional `webhook_secret` setting (the secret key of the Paddle notification destination): the HMAC-SHA256 of the timestamp, a colon and the raw body, compared in constant time, with a timestamp within five minutes of the clock. A missing, wrong or stale signature, or a missing secret, is answered with 400.
- A valid `transaction.completed`, `transaction.paid`, `transaction.payment_failed`, `transaction.canceled` or `adjustment.updated` event only asks the host to read that transaction again (`data.id`, or `data.transaction_id` for an adjustment), through the host's order read request. Nothing is settled from the notification itself, so a repeated or replayed delivery only repeats a harmless read. Any other valid event is answered with 200 and ignored. A rejected adjustment is logged as a warning, because the host has no state for it.
- Tests for the signature check, the event reading, the endpoint, the gateway delegation and the manifest route and setting.

### Changed

- The manifest now declares the `endpoints` capability, the callback route and the `webhook_secret` setting in English, Russian and Armenian. Payments still settle through the host's status read, and without the secret setting every notification is refused.

## [1.2.0] - 2026-11-21

### Changed

- Built on `Hostpanel.Sdk` 3.11.0. `minHostVersion` is now 0.8.0, the first host release that ships `Hostpanel.Sdk` 3.11.0. The plugin no longer carries its own refund overload without a refund id, which on an older host is abstract, so the plugin would fail to load there.

### Removed

- The refund overload without a refund id. It only refused, and the SDK now gives it a default body that refuses the same way, so a refund still needs the host's refund id and nothing is sent without it.

## [1.1.0] - 2026-11-20

### Added

- The payer is a Paddle customer. When the host knows the payer's e-mail address, the plugin looks up the active Paddle customer for it (`GET /customers?email=`), creates one when there is none (`POST /customers`) and starts the transaction with that `customer_id`. The payer no longer retypes the address on the checkout and Paddle stops creating a duplicate customer for every invoice. Without an address the payment stays anonymous, as before. The address is sent only to Paddle and is never logged or put in an error message.
- Cancel an unpaid transaction (`IPaymentCancelPlugin`). A draft or ready transaction is canceled with `PATCH /transactions/{id}`. An already canceled one answers `AlreadyCancelled` without a call, and a paid, completed or any other status answers `NotCancellable`.
- Test Connection (`IPluginStatus`). The admin button makes a real authenticated read (`GET /event-types`): a refused key, a key of the other environment, a missing key and an outage are reported as unavailable, without the key or Paddle's text.
- Tests for `PaddleCurrencies`, `PaddleTaxCategories`, `PaddleRequests` and `PaddleEndpoints`, for the timeouts on a fake clock, for the unsupported refund overload and for every new call.

### Changed

- The gateway takes its clock through an internal constructor, like the other payment plugins, and the request timeout runs on it, so tests pass the 30 second deadline without waiting.
- `RefundAsync(string, long, CancellationToken)`, the overload without a refund id, now throws `NotSupportedException`. A retry of it would have created a second refund. The host calls the overload that takes a `RefundInstruction`.
- `PaddleFailureKind` moves from `Domain/Enums` to `Infrastructure/Exceptions/Enums`, because it describes an Infrastructure exception (layout rule of `rules/plugin.md`). A new kind, `NotCanceled`, covers a cancel Paddle answered without canceling.
- `PaddleTransactionStatus` keeps only the statuses the code acts on (`draft`, `ready`, `paid`, `completed`, `canceled`). `billed` and `past_due` read as unknown, which is not finished, as before.
- The README documents the residual risk of the unpinned checkout host, and the assumptions to verify in the sandbox that this release adds.

## [1.0.2] - 2026-11-12

### Changed

- Calls to Paddle go through the SDK `PluginHttp` helper (`Hostpanel.Sdk` 3.7.0): the deadline, the wrapping of a refused or dropped connection, the check of the final host and a size limit of 1 MiB on the answer body replace the hand-written versions. A transport fault arrives as `PluginHttpException` with `PluginHttpFault.Transport` and is mapped to `PaddleApiException` in one place, without the address or the cause.
- The `Hostpanel.Sdk` pin moves from 3.5.0 to 3.7.0.

### Added

- Tests for an oversized answer and `PluginHttpContract.AssertRedirectIsNotFollowedAsync`.

## [1.0.1] - 2026-11-12

### Fixed

- A Paddle status word is matched by exact name only: a word with a comma, a digit, a space or any other non-letter now reads as unknown, so a malformed list of statuses can no longer combine into a member that counts as paid.

## [1.0.0] - 2026-11-11

### Added

- First release: a Paddle Billing payment gateway built on `Hostpanel.Sdk` 3.5.0.
- Start a payment: a transaction for one invoice amount that is not in the product catalog, tax inclusive, with the checkout address Paddle returns. The address must be `https` and open the very transaction that was created.
- Read the status: `paid` and `completed` are paid only when the answer names the requested transaction, the configured currency and a positive total; otherwise the status stays pending. `canceled` is declined, everything else is pending.
- Refunds through adjustments. The host's refund id is written into the adjustment reason, and a retried refund answers the adjustment that carries it instead of making a second one, and no other adjustment is ever taken for it.
- No webhook: payments settle through the host's status polling, which reads Paddle's own state each time.
- A key is accepted only when its prefix matches the mode, `pdl_sdbx_` in sandbox and `pdl_live_` in live, before any call.
- Settings: API key, mode (sandbox or live), currency and tax category, with English, Russian and Armenian labels.
- Marketplace listing: a cover and three screenshots in `screenshots/`, with their editable sources in `design/`.
- The plugin icon, the cover and the screenshots use the official Paddle logo, with its shapes and colours unchanged.
