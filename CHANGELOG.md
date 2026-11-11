# Changelog

All notable changes to this plugin are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the plugin follows
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [1.0.0] - 2026-11-11

### Added

- Marketplace listing: a cover and three screenshots in `screenshots/`, with their editable sources in `design/`.
- First release: a Paddle Billing payment gateway built on `Hostpanel.Sdk` 3.5.0.
- Start a payment: a transaction for one invoice amount that is not in the product catalog, tax inclusive, with the checkout address Paddle returns. The address must be `https` and open the very transaction that was created.
- Read the status: `paid` and `completed` are paid with the amount and currency the host compares with the invoice, `canceled` is declined, everything else is pending.
- Refunds through adjustments. A retried refund is recognised by the total Paddle reports and answers the earlier adjustment instead of making a second one.
- Webhook verification with the `Paddle-Signature` header (timestamp and HMAC SHA256, several signatures while a secret rotates, five minute tolerance), repeated events recorded once.
- Settings: API key, webhook secret, mode (sandbox or live), currency and tax category, with English, Russian and Armenian labels.
