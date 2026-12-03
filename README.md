# Hostpanel Paddle plugin

[Hostpanel](https://github.com/innovayse/hostpanel) |
[Documentation](https://hostpanel.innovayse.com/docs/) |
[Payment gateway guide](https://hostpanel.innovayse.com/docs/payments/gateways) |
[Discord](https://discord.gg/NfqTkyTgD)

A payment gateway plugin for [Hostpanel](https://github.com/innovayse/hostpanel), owned and published by Innovayse. Clients pay an invoice
on Paddle's checkout; the plugin reports the payment to the host and refunds it on request. It uses the **Paddle Billing**
API (not Paddle Classic). It is an external plugin: a separate .NET class library that references only the published
`Hostpanel.Sdk` package.

- Plugin id: `paddle`, type `Payment`, manifest version 2.
- SDK: `Hostpanel.Sdk` **3.19.0** from nuget.org, pinned in `Directory.Packages.props`.
- Target: `net8.0`.
- License: proprietary, all rights reserved by Innovayse (see `LICENSE`).

## Paddle is the merchant of record

Paddle sells the product to the payer itself: it is the merchant of record. It calculates, collects and remits sales tax
and VAT, handles the payer's invoice and receipt, and pays the merchant out. The plugin therefore creates every
transaction **tax inclusive**: the amount of the Hostpanel invoice is exactly what the payer pays, and Paddle works the tax
out of it. The `tax_category` setting names the category Paddle uses for that calculation; Paddle approves categories per
account, so pick one your account may sell.

## What it does

| Host operation | Paddle API | Notes |
|---|---|---|
| Start a payment | `POST /transactions` | One item with a non-catalog price and product (created inline for this transaction), quantity one, automatic collection, tax inclusive, in the invoice currency the host sends (the configured currency when the host sends none). The amount is the invoice amount in minor units, written as Paddle's text of the currency's lowest denomination. The payer is sent to `checkout.url`, which Paddle builds from the default payment link of your account. The address must be `https`, carry no credentials and carry `_ptxn=<transaction id>` for the transaction just created, or the payment is refused with an error saying the checkout address does not open the transaction. The host name is not pinned to a Paddle domain: see "Checkout address" below. |
| Read the status | `GET /transactions/{id}` | A paid or completed transaction that passes the checks in "Settlement" is `Paid`, with the transaction id, the total and the currency for the host to compare with the invoice. `canceled` is declined. Every other status, known or not, is pending (`past_due` included: no money was taken and Paddle may still collect it), so an unknown status never counts as paid. A declined or pending answer whose latest payment attempt (`payments[]`, newest `created_at`) carries an `error_code` reports a failure reason from the SDK's fixed list (see "Failure reasons"); Paddle's own code never reaches the client. A transaction id Paddle does not know (404) is declined; an outage is raised so the host asks again. |
| Payer | `GET /customers?email=`, then `POST /customers` | When the host knows the payer's e-mail address, the active Paddle customer of that address is reused, or created when there is none, and the transaction is made for that `customer_id`: the payer does not retype the address, and Paddle keeps one customer for the payer. Without an address the payment is anonymous. The address is sent to Paddle only and is never logged or put in an error. |
| Cancel an unpaid payment | `GET /transactions/{id}`, then `PATCH /transactions/{id}` | A `draft` or `ready` transaction is set to `canceled`. One that is already canceled answers `AlreadyCancelled` with no second call. A paid, completed or any other status answers `NotCancellable`: only a refund moves paid money back. |
| Test Connection | `GET /event-types` | A cheap authenticated read. A missing key, a key of the other environment, a refused key (401 or 403) and an outage are reported as unavailable, with no key and no Paddle text. |
| Refund | `GET /transactions/{id}`, `GET /adjustments`, then `POST /adjustments` | A partial refund adjustment (`action: refund`) on the transaction's line item for the exact amount. `pending_approval` and `approved` are accepted; `rejected`, `reversed` and unknown statuses are raised, never reported as done. |

Amounts: Paddle takes an amount as a string of the currency's lowest denomination, the same unit as the host's minor units,
so the digits are passed through unchanged (`1050` is 10.50 US dollars and 1050 yen).

## Settings

Configured on the Integrations page after installing the plugin.

| Key | Type | Required | Meaning |
|---|---|---|---|
| `api_key` | secret | yes | A server-side API key from Paddle, Developer tools, Authentication. Stored encrypted by the host and never logged. A sandbox key starts with `pdl_sdbx_` and is the only key accepted while the mode is `sandbox`; a live key starts with `pdl_live_` and is the only key accepted with `live`. Any other key is refused before any call, so a live key is never sent to the sandbox, a sandbox key never to live and a key of unknown origin never anywhere. |
| `mode` | select: `sandbox`, `live` | yes | Environment. An empty value means sandbox; any other value is refused, so a typo cannot reach live money. |
| `currency` | select (25 currencies) | yes | The fallback currency, used only when the host does not send the invoice currency. Paddle is offered for an invoice in any of the 25 currencies and charges it in that currency. |
| `tax_category` | select | yes | Tax category of the product Paddle creates for each invoice. Defaults to `standard`. |
| `webhook_secret` | secret | no | The secret key of a Paddle notification destination. Without it every notification is refused and payments still settle through the status checks. See "Settlement". |

Sandbox and live are separate Paddle accounts with separate keys.

## Checkout address

Paddle opens the checkout on the default payment link of your account, which is either a Paddle-hosted checkout or a page
on your own approved domain, so the plugin cannot pin the address to one Paddle domain. It accepts an address that is `https`,
has no user name or password and carries the `_ptxn` of the transaction it just created. The address comes from Paddle's
answer to an authenticated call, never from the payer or the host. The manifest declares no
external origins, because the plugin has no page, so a custom payment link domain needs nothing added there. Set the default
payment link in the Paddle dashboard to the domain you want.

Residual risk: the host name is not pinned, so the check proves that the address is `https`, has no credentials and opens
the transaction just created, but not that the page is on a domain you own. Anyone who can change the default payment link
of your Paddle account, or who can change what Paddle answers to an authenticated call, can point the payer to another
page. Keep access to the Paddle account and to the API key tight, and review the default payment link after any change of
account access.

## Set up in Paddle

1. Under Checkout, Checkout settings, set a **default payment link** (a Paddle-hosted checkout or a page on your own
   approved domain). Without one Paddle refuses to create a transaction. Set the success redirect of that checkout to
   your panel so the payer comes back after paying.
2. Create an API key and paste it into `api_key`.
3. Optional, to settle payments sooner: under Developer tools, Notifications, add a destination of type URL that points to
   `/api/plugins/paddle/callback/webhook` on your panel, subscribe it to `transaction.completed`, `transaction.paid`,
   `transaction.payment_failed`, `transaction.canceled` and `adjustment.updated`, and paste its secret key into
   `webhook_secret`.

## Failure reasons

Paddle's `payments[].error_code` of the latest attempt is mapped to the SDK's `PaymentFailureReason`; the host shows the
client a sentence of its own for the value.

| Paddle `error_code` | Reason |
| --- | --- |
| `not_enough_balance` | `InsufficientFunds` |
| `expired_card` | `ExpiredPaymentMethod` |
| `invalid_payment_details`, `redacted_payment_method` | `InvalidPaymentDetails` |
| `authentication_failed`, `payment_attempt_expired` | `AuthenticationFailed` |
| `fraud`, `blocked_by_policy` | `FraudSuspected` |
| `invalid_amount`, `transaction_not_permitted` | `LimitExceeded` |
| `preferred_network_not_supported`, `prepaid_card_not_supported` | `PaymentMethodNotSupported` |
| `blocked_card`, `declined_not_retryable` | `PaymentMethodBlocked` |
| `issuer_unavailable`, `psp_error`, `system_error` | `ProcessingError` |
| `declined`, `canceled`, `unknown`, `already_canceled`, `already_refunded`, any later code | `Declined` |

## Settlement

Payments settle only through the host's status read: the host calls `GetStatusAsync`, which reads Paddle's own state of the
transaction every time. A paid status is trusted only when the answer names the requested transaction, a currency
this plugin charges in (the transaction's own `currency_code`, which is reported to the host so the host refuses any currency
other than the invoice's) and a positive total; a paid answer that fails any of these stays pending and a warning is logged, so a
payment is never credited without an amount.

A notification never settles anything either. With the `endpoints` capability the plugin serves `POST /webhook` under
`/api/plugins/paddle/callback/`. A delivery is accepted only when its `Paddle-Signature` header (`ts` and `h1`) verifies: `h1` is
the HMAC-SHA256 of the timestamp, a colon and the raw body, keyed with the `webhook_secret` of the destination, compared in
constant time, and the timestamp must be within five minutes of the clock. A missing, wrong or stale signature, or a missing
secret, is answered with 400. A valid delivery of `transaction.completed`, `transaction.paid`, `transaction.payment_failed`,
`transaction.canceled` or `adjustment.updated` only asks the host to read that transaction again (`data.id`, or
`data.transaction_id` for an adjustment) and is answered with 200, as is any other event. A rejected adjustment is logged as
a warning, because the host has no state for it. A repeated delivery only repeats a harmless read request.

## Refunds and cancelling

The host calls `RefundAsync(RefundInstruction)`. Paddle has no idempotency key for an adjustment, so the host's `RefundId`
is written into the adjustment's reason (`Refund issued by the merchant, reference <RefundId>`). On a retry the plugin lists
the refund adjustments of the transaction and answers the standing one (waiting for approval or approved) whose reason names
the same refund id, exactly, instead of creating another. No other adjustment is taken for it, so a refund made by hand in
the Paddle dashboard is never mistaken for the host's.
If Paddle holds more refunds than one page of 200, the plugin fails closed rather than guess. The overload without a refund id cannot tell a retry from a new refund, so it throws `NotSupported`; the host calls the one that carries the refund id.

A refund that Paddle holds as `pending_approval` is reported to the host as made, as before. The host has no way to be told later that Paddle rejected it, so check the pending refunds in the Paddle dashboard.

Cancelling (`IPaymentCancelPlugin`) is allowed only for a transaction that is still `draft` or `ready`; see the table above.

## Not built yet

These need a change of the plugin SDK or a decision of the owner, so they are not in this plugin: a
reversal state after a payment is paid, a return to the invoice after payment (Paddle has no per-transaction success
address, so the payer comes back through the static redirect set in Paddle), a customer portal and saved payment methods
(they need client pages), business details for reverse charge, and the tax preview (Paddle already takes the tax out of the tax-inclusive amount, so a second tax
calculation in the host would count it twice).

## Install

1. Download the signed ZIP from the plugin page on the plugin marketplace and check it against the `.sha256` file.
2. Add the public key of the release to the host: `PluginSigning__OperatorKeys__0__KeyId` and
   `PluginSigning__OperatorKeys__0__PublicKey` (the key id and public key are published with the download). A package
   signed with an unknown key is refused with `PLUGIN_SIGNATURE_KEY_UNKNOWN`.
3. In Hostpanel open Settings, Plugin Manager, Install Plugin and upload the ZIP. Restart from the banner.
4. Open Integrations, the Paddle card, enter the credentials, choose sandbox first, save and enable.

## Testing against the sandbox

Needs a Paddle sandbox account with a default payment link, and an API key. Set `mode` to
`sandbox`, create an invoice in the configured currency, pay it with a Paddle test card, return to the panel, and check
that the invoice is paid and the Gateway Transaction Log shows the transaction id. Then refund from the admin invoice and
check the adjustment in the sandbox dashboard.

## Development

```bash
dotnet restore Innovayse.Hostpanel.Plugins.Paddle.sln
dotnet build Innovayse.Hostpanel.Plugins.Paddle.sln -c Release
dotnet test Innovayse.Hostpanel.Plugins.Paddle.sln -c Release
```

The tests run against a fake HTTP handler that answers canned Paddle JSON, so they need no network and no credentials.
They cover the request bodies and headers, the checkout address check, the status mapping, refunds and their retry,
configuration, the API key and mode check, the layer rules, and that `plugin.json` reads as the SDK manifest, names the
entry point and declares exactly the settings the code reads.

Layout:

```
src/Innovayse.Hostpanel.Plugins.Paddle/
  Domain/            currencies, amounts, status words, API key check, transaction value types, enums
  Application/       PaddlePaymentGateway (the entry point), status mapping, Interfaces/IPaddleApi (the port)
  Infrastructure/    PaddleApiClient, request bodies, endpoints, Dtos/ (Paddle JSON), Configuration/, Exceptions/
  plugin.json        the manifest shipped in the package
  assets/icon.png    the plugin icon named by "icon" in plugin.json (the brand's official square app icon, PNG)
screenshots/   the cover and three screenshots the marketplace shows (WebP, at most 2 MiB each), shipped in the package
design/        the editable SVG source of each image (not packaged)
tests/Innovayse.Hostpanel.Plugins.Paddle.Tests/   mirrors src/, plus Architecture/ and Support/
rules/                                            the house rules for this repository (start with rules/README.md)
.github/workflows/                                ci.yml, release.yml
```

See `CONTRIBUTING.md` and `rules/`. In short: XML documentation on every type and member including private ones and tests,
braces on every block, one type per file, closed value sets are enums, and a secret is never logged or put in an exception
message.

## Signing and release

The package is signed with an Ed25519 key that belongs to Innovayse. The private key exists only as a secret of the
protected `release` environment of this repository; it is never in the repository, in a log or on a branch workflow.
The steps, the one-time setup and the marketplace upload are the same as for the other Innovayse payment plugins and are
described in `rules/plugin.md` and in the header of `.github/workflows/release.yml`.

1. Raise `<Version>` in the project file and `version` in `plugin.json` to the same number, and add a `CHANGELOG.md` section
   headed `## [X.Y.Z]` with at least 10 characters of notes.
2. Merge to `main` once `ci.yml` is green.
3. Push the tag `vX.Y.Z` on the merged commit. `release.yml` checks the versions, builds and tests, waits for a reviewer to
   approve the `release` environment, signs `Innovayse.Hostpanel.Plugins.Paddle.dll`, `plugin.json`, `CHANGELOG.md` and
   `assets/icon.png` and the `screenshots/` images, publishes `hostpanel-paddle-X.Y.Z.zip` with its SHA-256 as a GitHub release and uploads the same zip to
   the plugin marketplace. The plugin id `paddle` must already exist under the official publisher.

## Assumptions to verify in the sandbox

The behaviour below follows Paddle's published Billing documentation and has been tested only against canned answers.
Confirm it with a sandbox account before going live:

- A transaction created with an inline price and product (`tax_category`, `tax_mode: internal`) is accepted, and the answer
  carries `checkout.url` with `_ptxn` once a default payment link is set.
- A partial refund adjustment for the line item amount is accepted, and its amount is the tax-inclusive amount the payer
  paid (the plugin relies on the price being tax inclusive).
- A refund of a transaction that is `paid` but not yet `completed` may be refused by Paddle until it completes; the plugin
  raises Paddle's refusal and the host retries.
- Listing adjustments with `transaction_id`, `action=refund` and `order_by=id[ASC]` returns the oldest first.
- The reason written on a refund adjustment, which carries the host refund id, may be shown to the payer by Paddle (the
  create-adjustment page says only that it is kept for record keeping, and an adjustment takes no `custom_data` to hold the id
  elsewhere), and Paddle accepts a reason of that length. The id is an opaque reference, so showing it costs nothing.
- Listing customers with `email=` returns only active customers and matches the address exactly, so an address that differs
  in case from the stored one may not be found, and then a customer create is refused by Paddle as a duplicate. An archived
  customer of the same address has the same effect. The plugin raises that refusal and the payment is not started.
- Canceling a `ready` or `draft` transaction with `PATCH /transactions/{id}` and the body `{"status":"canceled"}` is accepted
  for an automatically collected transaction, and the answer shows `canceled`.
- `GET /event-types` is allowed for an API key with the permissions this plugin needs; a key limited so that it cannot read
  it would show Test Connection as refused even though payments work.
- The adjustment status words the plugin reads (`pending_approval`, `approved`, `rejected`, `reversed`) are the ones Paddle
  uses, and `website-hosting` is a tax category your account has approved.
- The success redirect of the checkout brings the payer back to the panel; the plugin does not send a return address.
- The currencies in the `currency` setting are all accepted for checkout by your account and take amounts in the minor unit.
- The `Paddle-Signature` header reads `ts=<unix seconds>;h1=<hex>`, and `h1` is the HMAC-SHA256 of `<ts>:<raw body>` keyed
  with the secret of the notification destination. Paddle may send more than one `h1` while it rotates a secret, and one
  match is enough.
- An `adjustment.updated` event names its transaction in `data.transaction_id`, and the transaction events name it in
  `data.id`.
- A transaction id is `txn_` followed by 26 lower case letters or digits, and the plugin ignores an event whose id does not
  have that shape.
- The five minute tolerance on the signature timestamp is this plugin's own choice, not a value Paddle documents. A
  delivery whose clock differs by more is refused with a 400, so keep the server's clock accurate.

## Brand assets

The Paddle name and logo belong to Paddle. The plugin icon, `src/Innovayse.Hostpanel.Plugins.Paddle/assets/icon.png`, is Paddle's official square app icon as published on paddle.com. The logo in the
images under `design/` and `screenshots/` is Paddle's own logo as published on paddle.com, with its shapes and colours
unchanged, used only to identify the integration. Source:
`https://www.paddle.com/_next/static/media/paddle-logo.3nuh_p47ikphg.svg` (light on dark) and
`https://www.paddle.com/_next/static/media/paddle-logo-inverted.02kelud1d95as.svg` (dark on light). This plugin is made and
published by Innovayse.

## Security

- The API key is a `Secret` setting, kept out of logs, exception messages and `ToString`.
- Responses from Paddle are never copied into errors: a failure carries the operation, the HTTP status, Paddle's error code
  and its request id only.
- Paddle ids are escaped before they are put in a path or a query.
- The API key must positively match the mode before any call is made.
- Report vulnerabilities privately to Innovayse; do not open a public issue with credentials in it.
