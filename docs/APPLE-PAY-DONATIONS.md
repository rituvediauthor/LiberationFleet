# Apple App Store donations (Apple Pay + nonprofit approval)

**Not legal advice.** Confirm with counsel before App Review.

Apple Guideline **3.2.1 (vi)** / **3.2.2 (iv)** (paraphrased):

- **Approved nonprofits** may fundraise **inside** their own app if campaigns follow the guidelines and offer **Apple Pay** support, disclose how funds are used, follow law, and make tax receipts available.
- **Everyone else** must **not** collect charity/fundraising money inside the app — only **outside** (for example Safari / a website).

Liberation Fleet Co. is a US nonprofit. In-app Stripe Checkout **without** nonprofit Apple Pay approval is a common rejection. Do the steps below **before** the next iOS submit that shows Donate.

Official references:

- [Apple Pay for Donations](https://developer.apple.com/apple-pay/nonprofits/)
- [App Review Guidelines §3.2.1 (vi)](https://developer.apple.com/app-store/review/guidelines/#other-business-model-issues)
- [Configure Apple Pay (Merchant ID)](https://developer.apple.com/help/account/capabilities/configure-apple-pay/)
- [Stripe Apple Pay](https://docs.stripe.com/apple-pay)
- [Candid Seals of Transparency](https://candid.org/claim-nonprofit-profile/how-to-earn-a-candid-seal-of-transparency/claim-your-profile/)

Related: [DONATION-SETUP.md](./DONATION-SETUP.md), [NONPROFIT-ENTITY-SETUP.md](./NONPROFIT-ENTITY-SETUP.md), [STORE-SUBMISSION.md](./STORE-SUBMISSION.md).

---

## What the app does today (after these code changes)

| Surface | Behavior |
|---------|----------|
| **Web / Android** | In-app amount picker → Stripe Checkout (system browser on native Android) |
| **iOS native, Apple Pay donations OFF** (default) | Donate CTAs open **Safari** (via `@capacitor/browser`) to the public web donate page (`https://liberationfleet.org/app/donate`). No in-app card collection. Matches Guideline 3.2.2 (iv) until you are approved. After adding/updating the Browser plugin, run `npx cap sync ios` and ship a **new** iOS build — otherwise taps can appear to do nothing. |
| **iOS native, Apple Pay donations ON** | In-app amount picker → Stripe Checkout in **Safari** (`@capacitor/browser`), where Apple Pay can appear. Set `Stripe:ApplePayDonationsEnabled=true` only after Parts A–D below. |

Config flag: **`Stripe:ApplePayDonationsEnabled`** (App Setting `Stripe__ApplePayDonationsEnabled`). Default **false**.

---

## Part A — Earn a Candid Seal of Transparency (US nonprofits)

Apple treats **any** active Candid Seal holder as approved for Apple Pay donations. Bronze is enough. Free.

### A.1 Create / sign in

1. Open [https://app.candid.org](https://app.candid.org) (or [candid.org](https://www.candid.org) → **Sign in**).
2. If you have no account: **Register** / **Create account**.
3. Use an **organization** email if you have one (e.g. `@liberationfleetco.org`) — Candid verifies those faster.
4. Confirm the verification email, then sign in again.
5. Optional overview page: [How to claim your profile](https://candid.org/claim-nonprofit-profile/how-to-earn-a-candid-seal-of-transparency/claim-your-profile/).

### A.2 Claim Liberation Fleet Co. (or get it listed first)

Candid only shows orgs it already knows about — almost always **501(c) nonprofits that appear in IRS records**. If search finds nothing, you usually need to **get listed** before you can **claim**.

#### A.2.1 Open the claim search (not the public donor search)

1. Stay signed in.
2. Open the claim tool directly:  
   **[https://app.candid.org/profile-claim](https://app.candid.org/profile-claim)**  
   (From the dashboard you may also see **Claim your nonprofit profile** / **My organizations** → claim.)
3. You want the screen that asks for organization name **or EIN** to **claim**, not a general “find a charity to donate to” search.

#### A.2.2 Search the right way (try these in order)

Have these on hand: **exact legal name** from Articles / IRS letter, and **EIN** as `XX-XXXXXXX` (nine digits **with the dash**).

1. **Search by EIN first** (most reliable).  
   Type the EIN **with the hyphen**, e.g. `12-3456789` → search / Enter.  
   Candid’s own help says to include the dash.
2. If nothing: try the EIN **without** the dash (`123456789`) once.
3. **Search by legal name** next. Use the **full** corporate name, e.g. `Liberation Fleet Co.`  
   Also try without punctuation: `Liberation Fleet Co` / `Liberation Fleet`.
4. Check spelling against the **IRS / state filing** name (not the app brand alone). A DBA (“Liberation Fleet”) may not match the legal entity.
5. If you see a result: open it and confirm **EIN + address + name** match your org. Then click **Claim** / **Claim this profile**.

#### A.2.3 After you click Claim

1. If Candid asks to verify you represent the org:  
   - Prefer completing verification with your **org email**, or  
   - Upload the **EIN issuance letter** (CP 575) or an **IRS affirmation / determination** letter when prompted.
2. If approval is automatic, you land on the profile / **My organizations**. Continue to **A.3**.
3. If not automatic: watch the org email. Candid support may email; reply with the documents they request. Do not start a second claim with a different account.

#### A.2.4 Still not in search? — Get listed (manual)

Candid auto-lists 501(c) orgs from IRS data. **New or missing orgs** need a manual listing. Official article: [Get your nonprofit listed on Candid](https://help.candid.org/s/article/Documentation-to-get-listed-on-Candid).

**Decide which case you are in:**

| Your situation | What to do |
|----------------|------------|
| You have an **IRS determination letter** (Form 1023 / 1023-EZ / 1024 approved) dated within ~**6 months**, but Candid search is empty | Email listing request (steps below) |
| Determination letter is **older than 6 months** and still not in search | Email **getlisted@candid.org** anyway with the letter + EIN; ask them what they need for a missing BMF listing |
| You have **state nonprofit + EIN** but **no** federal determination letter yet | Candid **will not** list you until the IRS issues the determination. Finish Form 1023 / 1023-EZ first ([NONPROFIT-ENTITY-SETUP.md](./NONPROFIT-ENTITY-SETUP.md) Step 7). Keep iOS Donate on Safari-only (`ApplePayDonationsEnabled=false`) until then |
| You only filed 1023 and are **waiting** on the IRS | Same: wait for the determination letter; Candid will not add you early |

**Email to get listed (independent 501(c) determination):**

1. Find the PDF of your **IRS Letter of Determination** (all pages). Candid does **not** accept substitutes for this path.
2. Compose email:
   - **To:** `getlisted@candid.org`
   - **Subject:** `Request to list nonprofit — Liberation Fleet Co. — EIN XX-XXXXXXX`
   - **Body** (edit to match):
     ```
     Please create a Candid profile for our organization so we can claim it and earn a Seal of Transparency (needed for Apple Pay donations).

     Legal name: Liberation Fleet Co.
     EIN: XX-XXXXXXX
     Website: https://liberationfleet.org
     Mailing address: [street, city, state, ZIP]
     Primary contact: [name], [org email], [phone]

     We searched https://app.candid.org/profile-claim by EIN (with dash) and legal name and found no profile.

     Attached: IRS Letter of Determination (all pages).
     ```
3. Attach the determination letter PDF.
4. Send. Wait for Candid’s reply that the profile exists (timing varies; often days).
5. Return to [https://app.candid.org/profile-claim](https://app.candid.org/profile-claim), search by **EIN with dash**, then **Claim** as in A.2.2–A.2.3.

**Group exemption subordinates** (rare for this project): Candid wants (1) an IRS document showing your name + EIN and (2) a parent letter (≤ 6 months) confirming you are under their group ruling — same inbox `getlisted@candid.org`. Details are on the help article above.

#### A.2.5 Checkpoint before A.3

You are ready for A.3 only when:

- [ ] Signed into Candid  
- [ ] Liberation Fleet Co. appears under **My organizations** (or you can open its profile editor)  
- [ ] You are the claimant / editor for that profile  

If you are blocked on “no determination letter,” pause Apple Pay Parts B–D and leave `Stripe__ApplePayDonationsEnabled=false` so the iOS app keeps donations in Safari.

### A.3 Fill required Bronze fields and publish

1. Open **My organizations** → **Edit** next to Liberation Fleet Co.
2. Open **See all required fields** for **Bronze** (checklist on the right).
3. Complete at least:
   - Mission statement  
   - Subject area  
   - Mailing address  
   - Website (`https://liberationfleet.org`)  
   - Primary contact name + email  
   - Leader name + role  
   - Donation: legal name, **EIN**, payment address (or the “don’t agree to share with partners” option if that matches counsel’s advice)
4. Click **Publish updates** (top right). Do not leave only a draft.
5. Confirm the public profile shows a **2025 Seal of Transparency** (Bronze or higher) within ~15 minutes.
6. Copy the **public profile URL** — paste it into App Review notes later.

Update the profile at least yearly so the Seal does not expire.

---

## Part B — Apple Developer: Merchant ID + Apple Pay capability

Account Holder or Admin. Bundle ID: **`com.liberationfleet.app`**.

### B.1 Create a Merchant Identifier

1. Open [developer.apple.com/account](https://developer.apple.com/account) → **Certificates, Identifiers & Profiles**.
2. Sidebar → **Identifiers** → **+**.
3. Select **Merchant IDs** → **Continue**.
4. **Description:** `Liberation Fleet donations`.
5. **Identifier:** `merchant.com.liberationfleet.app` (recommended; must match Xcode later).
6. **Continue** → **Register**.

### B.2 Enable Apple Pay on the App ID

1. **Identifiers** → filter **App IDs** → open **`com.liberationfleet.app`**.
2. Enable **Apple Pay** → **Edit** / **Configure**.
3. Check **`merchant.com.liberationfleet.app`** → **Save** → **Continue** → **Save**.

### B.3 Xcode capability (after `cap:sync`)

1. Mac: `cd liberationfleet.client` → `npm run cap:ios`.
2. Select the **App** target → **Signing & Capabilities**.
3. **+ Capability** → **Apple Pay**.
4. Add merchant ID **`merchant.com.liberationfleet.app`**.
5. Confirm Team is the **organization** team (not Personal Team).

### B.4 Payment processing certificate (via Stripe)

Do **not** create a random CSR in Keychain for Stripe — use Stripe’s CSR.

1. Stripe Dashboard → stay in **Live** for production (or Test for sandbox practice).
2. **Settings → Payment methods → Apple Pay** (or [iOS certificate settings](https://dashboard.stripe.com/settings/payments/apple_pay)).
3. **Add new application** / **Configure** → download Stripe’s **.certSigningRequest**.
4. Apple Developer → **Identifiers** → **Merchant IDs** → `merchant.com.liberationfleet.app`.
5. Under **Apple Pay Payment Processing Certificate** → **Create Certificate**.
6. Upload Stripe’s CSR → **Continue** → **Download** the `.cer`.
7. Back in Stripe → upload the `.cer`.
8. Confirm Stripe shows the certificate as **Active**.

---

## Part C — Stripe: domain verification (web + Safari Checkout)

Apple Pay on Stripe Checkout / Payment Request needs the **website domain** registered.

1. Stripe Dashboard → **Settings → Payment methods → Apple Pay**.
2. **Add new domain** → `liberationfleet.org` (and `www.liberationfleet.org` if you serve Checkout there).
3. Download the domain association file Stripe provides.
4. Host it at exactly:
   ```
   https://liberationfleet.org/.well-known/apple-developer-merchantid-domain-association
   ```
   (No extra extension; correct `Content-Type` as Stripe documents.)
5. In Stripe, click **Verify**. Do not enable iOS in-app Apple Pay donations until this is **Verified**.

If the Angular host does not serve `.well-known` yet, add a static file under `liberationfleet.client/src/.well-known/` (or Azure static route) and redeploy. See Part F.

---

## Part D — Turn on iOS in-app fundraising

Only after:

- [ ] Candid Seal visible on the public profile  
- [ ] Merchant ID + Xcode Apple Pay capability  
- [ ] Stripe Apple Pay cert Active  
- [ ] `liberationfleet.org` domain Verified in Stripe  
- [ ] Donation acknowledgments / EIN copy reviewed ([DONATION-SETUP.md](./DONATION-SETUP.md))

### D.1 Production App Setting

1. Azure Portal → production Web App → **Environment variables**.
2. Add or edit:
   - Name: `Stripe__ApplePayDonationsEnabled`
   - Value: `true`
3. Optional: `Stripe__ApplePayMerchantId` = `merchant.com.liberationfleet.app` (documented for native PassKit later).
4. **Apply** → **Restart** the Web App.

### D.2 Rebuild the iOS binary

```bash
cd liberationfleet.client
npm run build:native
npx cap sync ios
```

Open Xcode → archive a **new build** (bump CFBundleVersion) → TestFlight → confirm Donate opens the in-app amount picker, then Safari Checkout, and Apple Pay appears when the device has a card.

### D.3 Webhook events

Keep existing Checkout events. If you later use PaymentIntents for a native PassKit sheet, also send:

- `payment_intent.succeeded`
- `payment_intent.payment_failed` (optional)

---

## Part E — App Store Connect / Review notes

### E.1 Version notes (paste after Part A is done)

```
NONPROFIT / DONATIONS (Guideline 3.2.1 vi)
Liberation Fleet Co. is a US nonprofit. We hold a Candid Seal of Transparency:
[PASTE PUBLIC CANDID PROFILE URL]

Optional donations support hosting and development of the nonprofit platform.
They do not unlock features and are not peer mutual-aid transfers.

iOS: Donations use Stripe Checkout in Safari with Apple Pay when available
(Donate with Apple Pay / Apple Pay on Stripe Checkout). Merchant ID:
merchant.com.liberationfleet.app. Tax acknowledgments are emailed after payment.

Peer crew gifts are logged in-app and paid outside the app (Venmo/PayPal/Cash App/Zelle);
we do not hold that money.
```

### E.2 Until Part D is complete

Keep `Stripe__ApplePayDonationsEnabled` **false**. iOS Donate opens Safari to the website only. In Review notes say:

```
iOS donations: until Apple Pay nonprofit setup is complete in this build,
Donate opens Safari to https://liberationfleet.org/app/donate (funds collected
outside the binary per 3.2.2 iv). Candid Seal: [URL if already earned].
```

---

## Part F — Host the Apple domain association file

1. Create folder `liberationfleet.client/src/.well-known/`.
2. Place Stripe’s downloaded file as:
   `apple-developer-merchantid-domain-association`
   (no `.txt` extension).
3. Ensure `angular.json` copies `.well-known` into the build `assets` (or an equivalent static deploy rule on Azure).
4. Confirm in a browser:
   `https://liberationfleet.org/.well-known/apple-developer-merchantid-domain-association`
5. Re-run **Verify** in Stripe.

---

## Part G — Optional later: native PassKit sheet

Safari Checkout + Apple Pay satisfies “offer Apple Pay” for many reviews. For an in-binary **Donate with Apple Pay** sheet:

1. Keep Merchant ID from Part B.
2. Add a Capacitor Stripe / Apple Pay plugin compatible with Capacitor 6.
3. Call `POST /api/donations/apple-pay-intent` (PaymentIntent client secret already implemented).
4. Present PassKit; complete on `payment_intent.succeeded` webhook.

Do not enable a native sheet until Parts A–C are done.

---

## Checklist before the next iOS submit

- [ ] Candid Seal live + URL saved  
- [ ] Merchant ID registered and attached to App ID + Xcode  
- [ ] Stripe Apple Pay certificate Active  
- [ ] Domain association verified for `liberationfleet.org`  
- [ ] `Stripe__ApplePayDonationsEnabled` set intentionally (`false` = Safari-only; `true` = in-app picker + Safari Checkout with Apple Pay)  
- [ ] New archive + Review notes include Candid URL and donation explanation  
- [ ] Smoke-test on a physical iPhone with a Wallet card  
