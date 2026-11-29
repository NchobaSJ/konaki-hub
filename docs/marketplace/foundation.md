# Marketplace foundation

The Marketplace module uses a separate PostgreSQL schema and EF Core context. Apply its reviewed migration independently from Identity.

```bash
docker compose exec -T konaki-api dotnet tool restore
docker compose exec -T konaki-api dotnet ef database update \
  --context MarketplaceDbContext --project src/Modules/Marketplace --startup-project src/Konaki.Api
docker compose exec -T konaki-api dotnet build Konaki.sln
python3 apiTests/marketplace.py
```

The integration suite provisions a disposable PostgreSQL, API and matching worker stack. Its privileged reviewer and test accounts are isolated from the existing development database.

## Try the flow

1. Sign in and open **Provider profile** in the personal workspace. Save an individual or business draft, select its coverage, and submit it for publication review.
2. An administrator with `marketplace.providers.review` can publish it from **Provider review**. A published profile appears under **Browse published providers**. Publication is a content review and does not grant a verification badge.
3. A customer can call or email a published provider using the business contacts supplied on the provider profile. The same opted-in number is visible to the owner of a job when comparing that provider's quotation. Pausing a profile withdraws that number from both views. Konaki does not copy the contact information from the sign-in account.
4. In **Marketplace jobs**, draft a job and explicitly publish it. The job board shows “Konaki customer”, the district and the work details. A different account with a published provider profile can submit one quotation per job. The customer views quotations, calls a provider if desired, or closes/cancels the post.
5. Open the published profile from a separate browser profile and check **Profile visits** and **Viewing now** in the provider workspace.

Public routes are `/marketplace/providers`, `/marketplace/providers/[slug]`, `/marketplace/jobs` and `/marketplace/jobs/[id]`. The authenticated routes are `/marketplace/provider`, `/marketplace/my-jobs`, and `/admin/marketplace`. The existing fictional demo catalogue remains separate under `/explore`.

## Privacy and counting

Customer identity is omitted from public and provider-facing job projections. The job form only collects district-level location. Text checks reject common phone formats, email, links and numbered street addresses. These checks cannot reliably detect personal names, obfuscated contact details or every address format. Private photos can be attached to job drafts. They are visible only to the customer who uploaded them, including after publication. The public job board has no photo links.

A same-origin, HttpOnly random browser identifier yields a separately hashed visitor key for each provider. The browser sends a heartbeat when a published profile is visible and every 25 seconds while it remains visible. The provider dashboard refreshes every 15 seconds. A viewer expires after 75 seconds without a heartbeat. A returning browser counts again after 30 minutes of inactivity. Browsers that clear their cookie or use another device can count separately. An authenticated owner view is excluded when its access token is available. No visitor identity is displayed. Analytics are best-effort aggregate measurements available on Free Forever, Starter and Pro. Production analytics still need an agreed retention policy and additional bot filtering.

## Remaining marketplace phases

Provider membership, provider access to job photos, listing moderation and additional listing fields, messaging, review reporting and moderation, and a general notification centre require subsequent implementation.

Import the [Marketplace Postman collection](../api/Konaki-Marketplace.postman_collection.json) to exercise the implemented endpoints. Use the Identity collection to obtain local customer, provider and reviewer tokens.

## Photo uploads

Konaki stores image metadata in `marketplace.photos` and images in the Docker volume `marketplace_media`. The filesystem adapter sits behind `IObjectStorage`. `Marketplace:MediaPath` configures its root outside the HTTP document tree. Fresh deployments must apply the `MarketplacePhotos` migration with the same `MarketplaceDbContext` command above.

- Providers can upload one profile photo or logo, one cover photo and up to ten portfolio photos. Provider photos start pending. Someone with `marketplace.media.review` can approve or reject them in **Photo review**. Public previews require both approved imagery and a published provider profile.
- Customers can upload up to ten private photos per draft. The customer can preview and remove their own images. Marketplace reviewers have no access to job photos through the review endpoints.
- Uploads accept static JPEG, PNG and WebP. The API validates signatures and decoding and caps each file at 10 MiB, 16 megapixels and 6,000 pixels per side. SkiaSharp re-encodes an optimised WebP and a thumbnail, baking in orientation and omitting original metadata. The original upload is discarded.
- The browser supports file selection, drag-and-drop, preview, upload progress, retry and removal. File selection on mobile can open the device's camera or photo library.
- Review is manual. Malware scanning, job-photo sharing, photo reordering, and other attachment types are pending. Avoid faces, addresses, number plates and contact details in job photos. Metadata stripping cannot remove information visible in the image itself.

The storage adapter uses generated keys. HTTP downloads use database-backed ownership or publication checks. Deletion hides the metadata before removing binary objects. Storage failures are logged for cleanup.

## Provider verification

Use **Provider profile → Provider verification** to submit a business registration, qualification, trade certificate or licence as an image. Konaki accepts one pending application per provider. The evidence is stored privately as a re-encoded image. Avoid unrelated identity information and keep the relevant text legible.

Officers with `marketplace.verification.review` use **Administration → Provider verification** to open pending evidence and record an approval, rejection or request for more information. An officer cannot inspect or decide their own application through the review API. Decisions record the reviewer, reason and timestamp. Owners see the decision in their workspace and can mark it read. A background worker sends a generic outcome notification via the verified account email and retries delivery failures. Email delivery is at least once, so a failure after SMTP acceptance can cause a duplicate.

The public verified badge reflects approval independently of publication or any future Pro subscription. Changing the provider name or type clears the badge and is blocked during an open review. Evidence downloads through the verification API stop when the case is decided. Production still needs a verification-evidence retention policy and automated expiry or renewal.

## Service listings and named portfolio projects

From **Provider profile → Service listings and portfolio projects**, create a draft, choose approved photos already uploaded to your portfolio, and publish. A service uses on-site, remote, or combined delivery and fixed, starting, hourly, daily, or quotation-only pricing. Guests can browse and filter published services by category and district at `/marketplace/listings`. A provider's public profile includes published listings and named projects. A listing links to the provider and, when opted in, offers a direct phone call.

Only the profile owner can create, edit or change the status of entries. Pause an entry before editing, then publish it again. Archiving is permanent through this workflow. Pausing a profile hides all its public entries. Photo attachments use approved provider portfolio photos and disappear from the cards if the photo is removed. Attached photos may also appear in the provider's existing approved-photo gallery. The PostgreSQL `marketplace.offerings` table references the provider and stores the ordered attachment IDs.

The provider profile's primary category is included in every active subscription. During the free trial providers can publish in their primary category. The API checks category access at publication and on every public read. A separate listing moderation queue, availability schedules, tags, and detailed inclusions and exclusions remain pending.

## Subscriptions and simulated checkout

Apply the `MarketplaceSimulatedBilling` migration using the Marketplace command above. Open **Subscriptions** in a signed-in provider workspace at `/marketplace/billing`. The plan catalogue starts at M0 for Free Forever, M30 per month for Starter and M70 for Pro. Plan prices and limits come from `billing.plans`. Checkout records snapshot the applicable price and terms and serve as test invoices and receipts.

Development Compose defaults `MARKETPLACE_SIMULATED_PAYMENTS` to true. The simulator requires both the flag and the Development environment. Bank card, M-Pesa and EcoCash are simulated method labels. Checkout accepts a plan, a method and a unique UUID request key. Reusing the key returns the same checkout when the plan and method match. The amount comes from the server and the checkout form has no payment credential fields. Use the [Billing Postman collection](../api/Konaki-Billing.postman_collection.json) with a provider owner token and profile ID.

A successful checkout starts a one-month UTC term. If the following month is shorter, the paid term ends on its last day at the same UTC time. Basic to Pro starts immediately at full price with no proration. A paid renewal or Pro-to-Basic change starts at the current term's end. A change to Basic retains selected categories in order up to its limit, with primary first. Existing add-ons are honoured until their term ends. Cancellation records the provider's decision and preserves paid access through the paid periods. Renewals require another checkout. Free Forever limits apply at expiration. Existing records remain in the workspace.

The simulator supports immediate success, manual pending, delayed confirmation, failure, cancellation and expiry. The worker settles delayed requests and expires checkouts after 20 minutes. Only successful settlement grants access.

## Subscription renewal emails

The default reminders are due 7, 3 and 1 days before the paid term ends. Override the schedule with the indexed `Marketplace:Subscriptions:ReminderDays` array. An expiration notice accompanies the fallback to Free Forever. Set `Marketplace:Subscriptions:SendReminders` to false to disable the subscription email worker.

## Private direct service requests

Apply the `MarketplaceDirectRequests` migration using the Marketplace command above. Open a published provider profile or service listing and choose **Send a private request** or **Request this service**. Sign in, select a quotation, booking enquiry, or custom service, and send it. The form asks for district-level location and filters typical contact details using the public job rules. The request remains private and the provider sees the sender as “Konaki customer”.

Both parties can follow the request in **Direct requests** in their workspace. Only the selected provider can submit a quotation or decline the request. The customer can review the quotation, cancel the request, or call the provider's opted-in business number while the provider profile is published. The reply deadline closes new responses. Booking enquiries are requests for follow-up and do not reserve a time. Review, revisions and acceptance use the shared quotation workflow. Booking enquiries can lead to a confirmed appointment after the customer accepts a quotation. Direct request alerts are pending.

The Marketplace API uses the shared job and quotation records for direct requests. Public job queries and open-job actions exclude rows with a target provider. Import the [Marketplace Postman collection](../api/Konaki-Marketplace.postman_collection.json) and use its **Direct service requests** group with separate customer and provider tokens.

## Pro job matching and alerts

Apply the `MarketplaceJobMatching` migration using the Marketplace command above, then start the dedicated worker with `docker compose up -d --no-deps --build konaki-worker`. Sign in as a provider with an active Pro term and open **Job alerts**. Enable in-app alerts, email alerts, or both. Both channels default to off. From a different account, publish a public job in the provider's primary or selected service category and in their district or declared service area. Check **Job alerts** or Mailpit for the result. Basic providers can still browse jobs and submit quotations manually.

The worker reads channel entitlements from the billing plan. Matching requires a published provider profile, an active verified account and a current paid term. Expired terms in grace do not qualify. Private requests and previously published jobs do not enter matching. The email includes the public job summary and a sign-in link. Private customer contact fields are omitted. Opening the alert rechecks job availability and the provider's entitlement and preferences. Any job details shown use the existing anonymous job projection.

An outbox record commits with publication. The worker handles matches in batches and persists one record per job and provider, with email status and read history. It leases pending work, retries failures with exponential backoff, and checks eligibility again before a delayed email. A process crash after SMTP acceptance and before recording delivery can cause a duplicate. The dedicated worker handles matching and delivery for job alerts. Availability rules, a general notification centre, and moving the existing billing and verification tasks to the worker are pending.

## Quotation review and acceptance

Apply the `MarketplaceQuotationVersions` migration using the Marketplace command above. Providers can review their submissions under **Provider profile → Submitted quotations** or through **Direct requests**. Customers open **View quotations** on their own job or open the quotation from a direct request. Comparison shows price, verification status, validity and the provider's opted-in business phone. Customers can sort by price or submission date.

A provider can revise the scope, amount and validity before the job's reply deadline or withdraw an open quotation. Earlier versions and the customer's change request are available to both parties. When no validity is supplied, the reply deadline applies. A customer can request changes, decline, or confirm acceptance of the submitted version. Only that job's customer and the quotation's provider can open its details. Providers cannot see competing bids.

Acceptance fixes the agreed version and price, awards the job, rejects other active bids, and closes public bidding in one transaction. The same transaction creates a booking and queues award notifications for the selected provider and other active bidders. Draft quotations, attachments, and shortlisting remain pending. The [Marketplace Postman collection](../api/Konaki-Marketplace.postman_collection.json) includes the quotation workflow.

## Trial and paid plans

See the freemium section for current pricing, limits and explicit trial activation. Previous payments remain in checkout history at their original prices.

## Itemised charges, awards and booking confirmation

Use **Add charge** when submitting or revising a quotation. Up to 20 charges can be recorded and their amounts must add up to the quotation total. Earlier versions retain their original charges. Existing total-only quotations remain usable.

After a quotation is accepted, **Bookings** shows the appointment to the customer and selected provider. The customer proposes a future time. The provider confirms that exact proposal or declines it so the customer can suggest another time. Existing accepted quotations are included. Booking history uses the anonymous customer label, and the customer can call only the provider's opted-in business number. Confirmed bookings retain the accepted price and scope.

Providers receive private in-app quotation outcomes even on trial or Basic. The worker delivers the corresponding generic emails with retry handling. The messages omit the customer's identity, price and other bidders' details. Existing awards are backfilled as bookings without sending old outcome emails. Direct booking without an accepted quotation remains pending.

## Rescheduling and service completion

Apply the `MarketplaceBookingCompletion` migration using the Marketplace command above. For a future confirmed appointment, either participant can propose a new time in **Bookings**. The other participant can approve or decline it. The original appointment stays confirmed until approval. The booking version prevents a response from applying to a proposal that has since changed.

After the appointment time, the provider can mark work complete. The customer can confirm completion or return the booking to Confirmed if work is outstanding. Completed bookings retain the accepted quotation and appointment. This flow does not start a payment or publish a review. Calendar checks also apply when a participant accepts a new appointment time.

## Booking cancellation, availability, reminders and reviews

Apply `MarketplaceCalendarRemindersReviews` and restart `konaki-worker` after the build. In **Bookings**, either participant can cancel an unscheduled booking, a proposed booking or a future confirmed appointment and provide a private reason. Completion and past confirmed appointments cannot be cancelled. The accepted quotation remains in history. Cancelling releases the calendar time.

In **Provider calendar**, enable availability limits and enter date-specific windows in Africa/Maseru time. Set appointment duration, minimum notice, and a buffer after each appointment. Leave limits disabled to confirm appointments individually with a 60-minute duration. With limits enabled and no windows, no new times can be confirmed. Calendar changes apply to new confirmations and accepted reschedules. Existing appointments keep their recorded duration. Confirmation serializes changes per provider and rejects overlapping appointments. The initial calendar has single-provider capacity and date-specific windows. Weekly recurrence and a multiple-worker calendar remain pending.

The worker sends an email to each eligible participant 24 hours before a confirmed appointment, or soon after confirmation for an appointment less than 24 hours away. It checks that the same appointment is still confirmed and in the future immediately before delivery. A reschedule queues reminders for the new time. Cancelled or obsolete reminders are suppressed. The email links to **Bookings** and omits customer and appointment details. Historical confirmed future appointments are queued by the migration.

The customer can publish one overall rating from 1 to 5 and a written review after confirmed service completion. A provider can add one public response. The public profile shows the average and review count along with the anonymised reviews. Review publication filters common contact details. Additional rating dimensions, review reporting, and moderator tools remain pending.

## Public provider contacts and workspace switching

Apply the `MarketplaceProviderBusinessEmail` migration using the Marketplace command above. Provider setup requires a business phone in international format and a business email. The public profile labels the provider’s base district separately from the list of service districts. Choose the primary district and any additional districts during setup. Contact details and districts can be updated from **Edit public details** without pausing a published profile.

Existing profiles can add their business email and confirm their public business number in the same editor. The migration leaves previously private numbers private until the provider saves the public contact form. Old pending profiles must supply both business contacts before they can be published. Profile name, type, headline and description changes still use the existing review flow.

A provider can switch primary service category to a category already included in their current category selection. A primary-category switch keeps the previous primary category in the selection for the current term. The API rejects out-of-plan listing category changes and continues to check entitlements at publication and on public reads.

After creating a provider profile, the same account can use **Switch to customer** or **Switch to provider** in the workspace header. Each view has its own navigation. The switch is saved for the current session.

## Provider administration and complimentary access

Apply `MarketplaceComplimentaryPlans` before starting the updated API. **Administration → Provider review** shows the publication queue and clickable business contacts. SuperAdmins also see **All providers**, including drafts, pending reviews and published profiles. Open a provider to see profile and account details, contacts, districts, listings, portfolio and photo statuses, verification outcomes, visit counts, subscription terms and checkout history. Private evidence remains in the verification review workflow.

In a provider’s details, choose Basic or Pro, set the duration in days, and click **Grant free access**. The term enables the same plan features immediately. There is no payment, invoice or auto-renewal. Active or scheduled terms and pending checkouts must be resolved before a grant. **Revoke complimentary access** ends the free term immediately. A remaining free trial resumes if the provider is still eligible. The admin history records the grant and revocation actors. Paid terms use the existing billing workflow.

## Public provider contact buttons

Apply `MarketplaceProviderContactChannels` using the Marketplace command above. Providers can mark their business number as WhatsApp-capable during profile creation or under **Edit public details**. **Chat on WhatsApp** appears only when the number is public and the provider enables that option. The **Call now** button opens the dialer when the visitor’s browser identifies as a phone. The number remains readable on desktop. **Visit Facebook** appears when the provider saves an HTTPS Facebook page link.

Food, Building and Renovation, and Tutoring and Education are available in the provider and job forms, marketplace filters, and subscription category selection.

## Freemium subscription and customer contact

Apply `MarketplaceFreemium`, `MarketplaceFreemiumUsage`, `MarketplacePortfolioPriority`, `MarketplaceContactBlocking` and `MarketplaceOpportunityPhotoConsent` after the Identity migrations.

| Plan | Monthly price | Categories | Published listings | Portfolio photos | Direct quotes | Competitive bids |
|---|---:|---:|---:|---:|---:|---:|
| Free Forever | M0 | 1 | 2 | 6 | 3 | 0 |
| Starter | M30 | 3 | 15 | 30 | Unlimited | 15 |
| Pro | M70 | Unlimited | Unlimited | 100 | Unlimited | Unlimited under request rate limits |

Starter retains the internal Basic identifier. Existing receipts keep their original price. New terms start only after simulated settlement. An eligible provider can choose a 14-day Pro trial in **Subscriptions**. Free Forever is the automatic fallback when a paid term or trial ends. Previously eligible legacy trials keep their original expiry. Existing paid terms and legacy purchased category allowances remain valid through the end of their terms. A monthly usage period uses the provider’s UTC monthly anniversary with calendar-day clamping for short months. Switching plans does not reset the counts. Initial successful quotes count even if revised, withdrawn or rejected.

From **Marketplace jobs**, customers can opt in to sharing photos with matching signed-in providers and save separate phone, WhatsApp and email choices for a draft or open job. Only values explicitly entered for that job can be disclosed. An authenticated matching Pro provider in the Provider workspace can use **Reveal contact details**. The accepted provider can still use the same access from a booking after a downgrade. Future disclosures stop when consent is removed. Reveals use no-store responses, a per-request limit and a configurable daily cap on unique jobs. Audit records include provider, job, last reveal time and channels, with no contact values.

Public provider profiles have **Share profile**, which generates a PNG QR code locally. Configure `NEXT_PUBLIC_APP_URL` for production canonical links. Profile statistics include totals and daily counts from the migration onward. Usage counts are available from the existing provider subscription endpoint.

Run the Marketplace integration suite using the command at the top of this guide. Use the public `/pricing` page to compare the plans. Run `python3 apiTests/email_verification_browser.py --pricing-only` to check the eight requested viewport sizes. Checkout remains a development-only simulation.
