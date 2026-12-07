# Donation campaign — founder setup (step-by-step)

The app ships with donation UI and Stripe Checkout. **Card numbers never touch Liberation Fleet servers.**

**Current live behavior:** production donate CTAs use in-app Stripe Checkout on **web and Android**. Staging still opens the GoFundMe campaign (no live Stripe there). Emergency bypass: set `USE_GOFUNDME_FOR_LIVE_DONATIONS` to `true` in `donation-nav.util.ts` and redeploy.

**iOS / App Store:** Apple requires nonprofit **Apple Pay** approval before in-app fundraising. Until `Stripe:ApplePayDonationsEnabled` is true, the iOS binary opens **Safari** to `https://liberationfleet.org/app/donate` (funds outside the app). Follow **[APPLE-PAY-DONATIONS.md](./APPLE-PAY-DONATIONS.md)** click-by-click (Candid Seal → Merchant ID → Stripe cert/domain → flip the flag → new archive).

Related: [AZURE-GO-LIVE.md](./AZURE-GO-LIVE.md) (Key Vault + public URL), [LAUNCH-CHECKLIST.md](./LAUNCH-CHECKLIST.md), [STORE-SUBMISSION.md](./STORE-SUBMISSION.md).

### Which environment am I configuring?

| Environment | Stripe mode | Where secrets live | When |
|-------------|-------------|--------------------|------|
| **Local** | **Test** (`sk_test_…`) | .NET user-secrets | Anytime while developing |
| **Azure staging** | **Test** (`sk_test_…`) | Staging Key Vault (e.g. `lfleetstagingkv`) | After [AZURE-GO-LIVE](./AZURE-GO-LIVE.md) Steps 6–9 |
| **Azure production** | **Live** (`sk_live_…`) | Production Key Vault (e.g. `lfleetproductionkv`) | After [AZURE-GO-LIVE](./AZURE-GO-LIVE.md) Step 11 |

Liberation Fleet “sandbox” / Docker is **not** Stripe Test mode. You must use Stripe’s Test toggle and `sk_test_…` keys until production go-live.

Do **not** put live keys in staging or user-secrets. Do **not** put test keys in production.

---

## Part A — Stripe account (once)

1. Open [https://dashboard.stripe.com/register](https://dashboard.stripe.com/register) and create an account.
2. Complete **business / identity / tax** onboarding (required for payouts).
3. **Settings → Bank accounts and scheduling** → add the **nonprofit org** bank account that should receive payouts.
4. Entity type: **nonprofit / company** with legal name + EIN (not individual), once the org exists.
5. Keep the Dashboard **Test mode** toggle **on** until Part D (production).

Optional polish (any time):

- [ ] Customer emails / receipts in Stripe
- [ ] Statement descriptor matching your brand
- [ ] Refund note in Privacy Policy / Community Standards
- [ ] Set `Organization:Ein` (and optional mailing address) so acknowledgment emails include your EIN
- [ ] Counsel review of `Organization:TaxExemptStatement` if you change the default copy

---

## Part B — Local development (Test mode only)

Checkout is disabled until the API sees a real `sk_test_…` key (not `change-me`).

**If you use Docker Compose** (`docker compose up`), put Stripe in the repo-root **`.env`** file — `dotnet user-secrets` only apply to `dotnet run`, not containers.

```env
STRIPE_SECRET_KEY=sk_test_...
STRIPE_WEBHOOK_SECRET=whsec_...
STRIPE_PUBLIC_APP_BASE_URL=http://localhost:8080
```

Then recreate the API container:

```powershell
docker compose up -d --force-recreate api
```

Webhook forward for Docker:

```powershell
stripe listen --forward-to http://localhost:8080/api/donations/stripe/webhook
```

**If you use `dotnet run`** (not Docker), use user-secrets instead:

```powershell
dotnet user-secrets set "Stripe:SecretKey" "sk_test_..." --project ".\LiberationFleet.Server\LiberationFleet.Server.csproj"
dotnet user-secrets set "Stripe:PublicAppBaseUrl" "https://localhost:49236" --project ".\LiberationFleet.Server\LiberationFleet.Server.csproj"
dotnet user-secrets set "Stripe:WebhookSecret" "whsec_..." --project ".\LiberationFleet.Server\LiberationFleet.Server.csproj"
```

### B.1 Database (dotnet run only)

```bash
dotnet ef database update --project LiberationFleet.Server
```

(Docker runs EF migrations on startup.)

### B.2 Verify locally

1. Confirm the donate page no longer says “Donations are being set up…”
2. Complete a test Checkout with card `4242 4242 4242 4242`.
3. Confirm profile donation totals update (requires webhook + matching `WebhookSecret`).
4. Confirm the receipt email receives a **donation acknowledgment** (legal name, amount, date, “no goods or services” statement). Set `Organization:Ein` so the letter includes your EIN.
5. Optionally repeat as a guest (signed out): enter a receipt email on `/app/donate` and confirm the acknowledgment arrives there. Guest donations have no `UserId` and do not appear in profile tax-year totals.

### Donation acknowledgment emails

On `checkout.session.completed` / `async_payment_succeeded`, the API emails a contemporaneous written acknowledgment to `AppDonations.ReceiptEmail` (guest-provided, or the signed-in user’s account email when left blank). Idempotent via `AppDonations.AcknowledgmentEmailSentAt`. Checkout and status endpoints are anonymous so guests can donate without an account.

Config (`Organization` section / `Organization__*` App Settings):

| Setting | Purpose |
|---------|---------|
| `LegalName` | Default `Liberation Fleet Co.` |
| `Ein` | EIN on the letter when set (`XX-XXXXXXX`) |
| `MailingAddress` | Optional; leave empty to omit from acknowledgments (recommended if the only address is a home address) |
| `TaxExemptStatement` | Short exemption / deductibility sentence (have counsel review) |

Local example:

```powershell
dotnet user-secrets set "Organization:Ein" "XX-XXXXXXX" --project ".\LiberationFleet.Server\LiberationFleet.Server.csproj"
```

---

## Part C — Azure staging (Test mode only)

Prerequisites: staging App Service + Key Vault exist ([AZURE-GO-LIVE.md](./AZURE-GO-LIVE.md) Steps 6–7). Terraform creates Key Vault name `{project}{environment}kv` → typically **`lfleetstagingkv`**.

### C.1 Keys in staging Key Vault

1. Stripe Dashboard → **Test mode ON** → Developers → API keys → copy `sk_test_…`.
2. Portal → **`lfleetstagingkv`** (or `terraform output key_vault_name` for staging) → Secrets.
3. `Stripe-SecretKey` → **New version** → paste `sk_test_…` → Create.
4. App Service (staging) → Configuration → confirm:
   - `Stripe__PublicAppBaseUrl` = staging HTTPS URL (**no trailing slash**)  
     (same host as `terraform output app_public_url`)
5. Restart the staging Web App.

### C.2 Staging webhook (Event destination)

Stripe’s UI now says **Add destination** (formerly “Add endpoint”).

1. Stripe Dashboard → **Test mode ON** → **Developers** → **Webhooks** (Event destinations) → **Add destination**.
2. **Event destination scope:** choose **Your account** (not Connected accounts — this app does not use Stripe Connect).
3. **API version:** leave the account default.
4. **Events to send** (select manually):
   - `checkout.session.completed`
   - `checkout.session.async_payment_succeeded` (recommended)
5. **Continue**.
6. Destination type: **Webhook endpoint** (or equivalent).
7. **Endpoint URL** (must match `Stripe__PublicAppBaseUrl` + path; no trailing slash on the host):
   ```
   https://app-lfleet-staging.azurewebsites.net/api/donations/stripe/webhook
   ```
   Or substitute your current staging host from `terraform output app_public_url`.
8. Create the destination → open it → **Signing secret** → Reveal → copy `whsec_…`.
9. Staging Key Vault → `Stripe-WebhookSecret` → New version → paste → Restart staging Web App.

Use a **separate** destination for staging vs production. Do not reuse a production `whsec_…` on staging.

### C.3 Verify staging

1. Open staging `/app/donate` → the client redirects to the GoFundMe campaign (staging has no live Stripe). Production and localhost use in-app Stripe Checkout.
   For Stripe test-key verification on a non-production host that still has Checkout configured, use test card `4242…`.
2. Destination / webhook delivery shows 2xx; profile totals update.
3. EF migrations run on App Service startup — confirm the app starts cleanly after deploy.

---

## Part D — Azure production (Live mode only)

Prerequisites: production infra applied ([AZURE-GO-LIVE.md](./AZURE-GO-LIVE.md) **Step 11**). Key Vault is typically **`lfleetproductionkv`** (from `environment = "production"` in `production.tfvars` — **not** created during staging).

### D.1 Production Key Vault keys

1. Stripe Dashboard → stay in your **live business account** (not a Sandbox).  
   In the current UI: account picker (often **upper left**) → if you see **Switch to sandbox**, you are already in **Live**. Do **not** open a sandbox for production keys.  
   (Older docs said “Test mode OFF” — Stripe renamed that to Sandboxes.)
2. Developers → API keys → copy `sk_live_…` (must start with `sk_live_`, not `sk_test_`).
3. Portal → **`lfleetproductionkv`** → Secrets → `Stripe-SecretKey` → New version → paste `sk_live_…`.

4. Set **`Stripe__PublicAppBaseUrl`** on the production Web App (Azure Portal — this is an **App Service environment variable**, not a Key Vault secret):

   1. Open [portal.azure.com](https://portal.azure.com) on subscription **LF_sub** (or whichever hosts production).
   2. Resource group **`rg-lfleet-production`** → Web App **`app-lfleet-production`**.
   3. Left menu → **Settings** → **Environment variables**  
      (older UI: **Configuration** → **Application settings**).
   4. Find **`Stripe__PublicAppBaseUrl`** in the list (use the search box if needed).  
      If it is missing: **+ Add** → Name = `Stripe__PublicAppBaseUrl`.
   5. Set **Value** to your production HTTPS origin with **no trailing slash**:
      - Custom domain ready: e.g. `https://liberationfleet.org` (same as `terraform output app_public_url` when `custom_domain_url` is set)
      - Otherwise: `https://app-lfleet-production.azurewebsites.net`
   6. Click **Apply** / **Save**.

5. Overview → **Restart** the production Web App (or wait until after D.2 webhook secret is saved, then restart once).

### D.2 Production webhook (new Event destination)

1. Open [https://dashboard.stripe.com](https://dashboard.stripe.com) → stay in your **live** business account (not a Sandbox).
2. Left nav → **Developers** → **Webhooks** / **Event destinations**.
3. **Add destination** (or **Add endpoint**) — do **not** edit the staging Test/Sandbox destination.
4. Same choices as staging C.2: scope **Your account**, default API version, same two `checkout.session.*` events.
5. **Endpoint URL:**
   ```
   https://liberationfleet.org/api/donations/stripe/webhook
   ```
   If you already added a live endpoint on `*.azurewebsites.net`, open it and **change the URL** to the custom domain instead of creating a second live destination.
6. New live `whsec_…` (only if you created a **new** destination) → production Key Vault `Stripe-WebhookSecret` → Restart production.  
   If you only edited the URL on an existing live destination, you usually keep the existing `whsec_…`.

### D.3 Verify production

1. One small real donation (to yourself if appropriate).
2. Confirm webhook/destination delivery 2xx and profile totals.
3. Confirm staging still uses **test** keys and its own destination.
---

## Product behavior (already in code)

- Campaign widget sits **above** **Next aid** on crew home and fleet home.
- Audience rules:
  - Hidden when `EmergencyLevel > 0`
  - Outside Dec 20–Jan 3 UTC: contributors only; every **30** days if not in need, every **60** if in need
  - Dec 20–Jan 3 UTC: everyone not in emergency (once per high-season window)
- Donate page presets: $5 / $10 / $25 / $50 / $100 + custom whole dollars
- Guests may donate without signing in (receipt email required); signed-in donors default to account email
- Profile shows app donation totals for previous + current calendar year (signed-in donations only)

---

## App Store Apple Pay (required for iOS in-app donate)

Do this before the next iOS submit that solicits donations inside the binary:

1. [APPLE-PAY-DONATIONS.md](./APPLE-PAY-DONATIONS.md) Parts A–C (Candid Seal, Merchant ID, Stripe Apple Pay cert + domain verify).
2. Set production App Setting `Stripe__ApplePayDonationsEnabled=true` and restart.
3. Rebuild / archive iOS (`npm run cap:sync` → Xcode) with Apple Pay capability attached.
4. Paste the Review notes from APPLE-PAY-DONATIONS.md Part E (include Candid profile URL).
5. Optionally add webhook event `payment_intent.succeeded` if you later use the native PassKit intent endpoint (`POST /api/donations/apple-pay-intent`).

## Not required for day one

- [ ] PayPal Giving / Donorbox
- [ ] Recurring subscriptions (Stripe Billing)
- [ ] Nonprofit processor switching
- [ ] Native PassKit sheet (Safari Checkout + Apple Pay is the first unlock; PassKit is optional later)

Peer-to-peer crew gifts use PayPal/Venmo/etc. **handles only** (no Stripe API).
