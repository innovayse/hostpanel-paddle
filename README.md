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
- SDK: `Hostpanel.Sdk` **3.5.0** from nuget.org, pinned in `Directory.Packages.props`.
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
| Start a payment | `POST /transactions` | One item with a non-catalog price and product (created inline for this transaction), quantity one, automatic collection, tax inclusive, in the configured currency. The amount is the invoice amount in minor units, written as Paddle's text of the currency's lowest denomination. The payer is sent to `checkout.url`, which Paddle builds from the default payment link of your account. The address must be `https` and carry `_ptxn=<transaction id>` for the transaction just created, or it is refused. |
| Read the status | `GET /transactions/{id}` | `paid` and `completed` are `Paid` with the transaction id as transaction id, plus the total and currency, which the host compares with the invoice. `canceled` is declined. `draft`, `ready`, `billed`, `past_due` and every unknown word are pending, so an unknown status never counts as paid. A transaction id Paddle does not know (404) is declined; an outage is raised so the host asks again. |
| Refund | `GET /transactions/{id}`, `GET /adjustments`, then `POST /adjustments` | A partial refund adjustment (`action: refund`) on the transaction's line item for the exact amount. `pending_approval` and `approved` are accepted; `rejected`, `reversed` and unknown statuses are raised, never reported as done. |
| Receive a webhook | none (verified locally) | Delivered by the host to the plugin's callback route; see "Webhooks" below. |

Amounts: Paddle takes an amount as a string of the currency's lowest denomination, the same unit as the host's minor units,
so the digits are passed through unchanged (`1050` is 10.50 US dollars and 1050 yen).

## Settings

Configured on the Integrations page after installing the plugin.

| Key | Type | Required | Meaning |
|---|---|---|---|
| `api_key` | secret | yes | A server-side API key from Paddle, Developer tools, Authentication. Stored encrypted by the host and never logged. Use a sandbox key while the mode is `sandbox`. |
| `webhook_secret` | secret | no | Secret key of the notification destination for the webhook route. Needed to verify webhooks; without it every delivery is refused. |
| `mode` | select: `sandbox`, `live` | yes | Environment. An empty value means sandbox; any other value is refused, so a typo cannot reach live money. |
| `currency` | select (25 currencies) | yes | The one currency the plugin charges in. The host offers Paddle only for invoices in this currency. |
| `tax_category` | select | yes | Tax category of the product Paddle creates for each invoice. Defaults to `standard`. |

Sandbox and live are separate Paddle accounts with separate keys, products settings and notification destinations.

## Set up in Paddle

1. Under Checkout, Checkout settings, set a **default payment link** (a Paddle-hosted checkout or a page on your own
   approved domain). Without one Paddle refuses to create a transaction. Set the success redirect of that checkout to
   your panel so the payer comes back after paying.
2. Create an API key and paste it into `api_key`.
3. Create a notification destination (Developer tools, Notifications) with the URL below, subscribe it to the events listed
   under "Webhooks", and paste its secret key into `webhook_secret`.

## Webhooks

The plugin declares one callback route in `plugin.json` (`api.callbacks`, with the `endpoints` capability) and receives it
through `IPluginEndpoints`:

```text
https://<your panel>/api/plugins/paddle/callback/webhook
```

Subscribe the destination to `transaction.paid`, `transaction.completed`, `transaction.canceled`, `transaction.past_due`,
`transaction.payment_failed`, `adjustment.created` and `adjustment.updated`.

What the plugin does with a delivery:

- It reads the `Paddle-Signature` header (`ts=<unix seconds>;h1=<hex>`), computes the HMAC SHA256 of `ts:<raw body>` with the
  webhook secret and compares it in constant time with every `h1` in the header (a header carries two while a secret
  rotates). The timestamp must be within five minutes of the clock in either direction, so a captured delivery cannot be
  replayed later. A missing header, a malformed one, a wrong signature, a changed body and a stale timestamp are all
  answered `400` as plain text that says nothing about why. With no `webhook_secret` saved every delivery is answered `400`.
- A verified event is recorded once in the plugin store under its event id, with the event type and the payment state it
  implies. A redelivery is answered `200` and changes nothing.
- An event type the plugin does not act on, or a body that is not an event, is answered `200`, so Paddle does not keep
  retrying it.
- The SDK gives a callback no way to settle a payment, so the webhook never decides a payment's state. Payments settle
  through `GetStatusAsync`, which the host's reconciliation polls and which always reads Paddle's own state.

## Refunds and cancelling

The host calls `RefundAsync(RefundInstruction)`. Paddle has no idempotency key for an adjustment, so a retry is recognised
the way the SDK describes for such gateways: the plugin lists the refund adjustments of the transaction, and when the ones
that stand (waiting for approval or approved) already add up to `AlreadyRefundedMinor + AmountMinor`, it answers the newest
of them instead of creating another. If Paddle holds more refunds than one page of 200, the plugin fails closed rather than
guess. The overload without a refund id cannot tell a retry from a new refund and always creates one.

The plugin does not implement `IPaymentCancelPlugin`: an unpaid transaction needs no call and lapses on Paddle's side.

## Install

1. Download the signed ZIP from the plugin page on the plugin marketplace and check it against the `.sha256` file.
2. Add the public key of the release to the host: `PluginSigning__OperatorKeys__0__KeyId` and
   `PluginSigning__OperatorKeys__0__PublicKey` (the key id and public key are published with the download). A package
   signed with an unknown key is refused with `PLUGIN_SIGNATURE_KEY_UNKNOWN`.
3. In Hostpanel open Settings, Plugin Manager, Install Plugin and upload the ZIP. Restart from the banner.
4. Open Integrations, the Paddle card, enter the credentials, choose sandbox first, save and enable.

## Testing against the sandbox

Needs a Paddle sandbox account with a default payment link, an API key and a notification destination. Set `mode` to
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
configuration, webhook signature verification, the layer rules, and that `plugin.json` reads as the SDK manifest, names the
entry point and declares exactly the settings the code reads.

Layout:

```
src/Innovayse.Hostpanel.Plugins.Paddle/
  Domain/            currencies, amounts, status words, signature check, transaction and webhook value types, enums
  Application/       PaddlePaymentGateway (the entry point), status mapping, Interfaces/IPaddleApi (the port)
  Infrastructure/    PaddleApiClient, request bodies, endpoints, Dtos/ (Paddle JSON), Configuration/, Exceptions/, Webhooks/
  plugin.json        the manifest shipped in the package
  assets/icon.svg    the plugin icon named by "icon" in plugin.json (plain SVG, no script or external reference)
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
   `assets/icon.svg` and the `screenshots/` images, publishes `hostpanel-paddle-X.Y.Z.zip` with its SHA-256 as a GitHub release and uploads the same zip to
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
- The success redirect of the checkout brings the payer back to the panel; the plugin does not send a return address.
- The currencies in the `currency` setting are all accepted for checkout by your account and take amounts in the minor unit.

## Security

- The API key and the webhook secret are `Secret` settings, kept out of logs, exception messages and `ToString`.
- Responses from Paddle are never copied into errors: a failure carries the operation, the HTTP status, Paddle's error code
  and its request id only.
- Paddle ids are escaped before they are put in a path or a query.
- A webhook without a valid, fresh signature is refused and moves nothing.
- Report vulnerabilities privately to Innovayse; do not open a public issue with credentials in it.
