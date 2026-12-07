# Apple Pay domain association

1. Stripe Dashboard → **Settings → Payment methods → Apple Pay** → add `liberationfleet.org`.
2. Download the association file Stripe provides.
3. Replace this folder’s placeholder by saving the file here as exactly:

   `apple-developer-merchantid-domain-association`

   (no `.txt` extension).
4. Deploy production so this URL returns 200:

   `https://liberationfleet.org/.well-known/apple-developer-merchantid-domain-association`

5. Click **Verify** in Stripe.

See [docs/APPLE-PAY-DONATIONS.md](../../../docs/APPLE-PAY-DONATIONS.md) Part C and F.
