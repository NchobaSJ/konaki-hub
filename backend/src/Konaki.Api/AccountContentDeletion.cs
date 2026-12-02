using Konaki.Identity.Infrastructure.Authentication;
using Konaki.Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Konaki.Api;

public sealed class AccountContentDeletion(KonakiIdentityDbContext database) : IAccountContentDeletion
{
    public async Task DeleteAsync(Guid[] userIds, CancellationToken cancellation)
    {
        if (database.Database.CurrentTransaction is null)
            throw new InvalidOperationException("Account deletion requires a database transaction.");

        await database.Database.ExecuteSqlInterpolatedAsync($"""
            SELECT "Id" FROM identity.users WHERE "Id" = ANY({userIds}) FOR UPDATE;

            CREATE TEMP TABLE purge_provider ON COMMIT DROP AS
                SELECT "Id" FROM marketplace.providers WHERE "OwnerId" = ANY({userIds});
            SELECT "Id" FROM marketplace.providers WHERE "Id" IN (SELECT "Id" FROM purge_provider) FOR UPDATE;

            CREATE TEMP TABLE purge_job ON COMMIT DROP AS
                SELECT "Id" FROM marketplace.jobs WHERE "CustomerId" = ANY({userIds})
                    OR "TargetProviderId" IN (SELECT "Id" FROM purge_provider);
            SELECT "Id" FROM marketplace.jobs WHERE "Id" IN (SELECT "Id" FROM purge_job) FOR UPDATE;

            CREATE TEMP TABLE purge_bid ON COMMIT DROP AS
                SELECT "Id" FROM marketplace.quotations WHERE "JobId" IN (SELECT "Id" FROM purge_job)
                    OR "ProviderId" IN (SELECT "Id" FROM purge_provider);
            CREATE TEMP TABLE purge_booking ON COMMIT DROP AS
                SELECT "Id" FROM marketplace.bookings WHERE "QuotationId" IN (SELECT "Id" FROM purge_bid);
            CREATE TEMP TABLE purge_photo ON COMMIT DROP AS
                SELECT "Id", "ObjectKey", "ThumbnailKey" FROM marketplace.photos WHERE "OwnerId" = ANY({userIds})
                    OR "ProviderId" IN (SELECT "Id" FROM purge_provider) OR "JobId" IN (SELECT "Id" FROM purge_job);

            INSERT INTO marketplace.account_file_cleanup ("ObjectKey")
                SELECT "ObjectKey" FROM purge_photo
                UNION SELECT "ThumbnailKey" FROM purge_photo
                UNION SELECT "ObjectKey" FROM marketplace.provider_verifications
                    WHERE "OwnerId" = ANY({userIds}) OR "ProviderId" IN (SELECT "Id" FROM purge_provider)
                ON CONFLICT DO NOTHING;

            DELETE FROM notifications.booking_reminders WHERE "BookingId" IN (SELECT "Id" FROM purge_booking);
            DELETE FROM marketplace.booking_reviews WHERE "BookingId" IN (SELECT "Id" FROM purge_booking);
            UPDATE marketplace.jobs SET "Status" = 'Closed' WHERE "Status" = 'Awarded'
                AND "Id" NOT IN (SELECT "Id" FROM purge_job)
                AND "Id" IN (SELECT "JobId" FROM marketplace.bookings WHERE "Id" IN (SELECT "Id" FROM purge_booking));
            DELETE FROM marketplace.bookings WHERE "Id" IN (SELECT "Id" FROM purge_booking);
            DELETE FROM notifications.award_notices WHERE "AccountId" = ANY({userIds}) OR "JobId" IN (SELECT "Id" FROM purge_job);
            DELETE FROM notifications.marketplace_notices WHERE "AccountId" = ANY({userIds}) OR "JobId" IN (SELECT "Id" FROM purge_job)
                OR "Href" IN (SELECT '/marketplace/quotations/' || "Id"::text FROM purge_bid);
            DELETE FROM marketplace.quotation_versions WHERE "QuotationId" IN (SELECT "Id" FROM purge_bid);
            DELETE FROM marketplace.quotations WHERE "Id" IN (SELECT "Id" FROM purge_bid);
            DELETE FROM notifications.job_matches WHERE "JobId" IN (SELECT "Id" FROM purge_job) OR "ProviderId" IN (SELECT "Id" FROM purge_provider);
            DELETE FROM marketplace.job_published_outbox WHERE "JobId" IN (SELECT "Id" FROM purge_job);
            DELETE FROM marketplace.photos WHERE "Id" IN (SELECT "Id" FROM purge_photo);
            DELETE FROM marketplace.jobs WHERE "Id" IN (SELECT "Id" FROM purge_job);
            DELETE FROM marketplace.offerings WHERE "ProviderId" IN (SELECT "Id" FROM purge_provider);
            DELETE FROM marketplace.provider_calendars WHERE "ProviderId" IN (SELECT "Id" FROM purge_provider);
            DELETE FROM marketplace.profile_visits WHERE "ProviderId" IN (SELECT "Id" FROM purge_provider);
            DELETE FROM marketplace.provider_verifications WHERE "OwnerId" = ANY({userIds}) OR "ProviderId" IN (SELECT "Id" FROM purge_provider);
            UPDATE marketplace.provider_verifications SET "ReviewerId" = NULL WHERE "ReviewerId" = ANY({userIds});
            UPDATE marketplace.photos SET "ReviewedBy" = NULL WHERE "ReviewedBy" = ANY({userIds});
            DELETE FROM billing.subscription_notices WHERE "TermId" IN (
                SELECT "Id" FROM billing.subscription_terms WHERE "ProviderId" IN (SELECT "Id" FROM purge_provider));
            DELETE FROM payments.simulated_checkouts WHERE "ProviderId" IN (SELECT "Id" FROM purge_provider) OR "OwnerId" = ANY({userIds});
            UPDATE billing.subscription_terms SET "GrantedBy" = NULL WHERE "GrantedBy" = ANY({userIds});
            UPDATE billing.subscription_terms SET "RevokedBy" = NULL WHERE "RevokedBy" = ANY({userIds});
            DELETE FROM billing.subscription_terms WHERE "ProviderId" IN (SELECT "Id" FROM purge_provider);
            DELETE FROM marketplace.providers WHERE "Id" IN (SELECT "Id" FROM purge_provider);

            DELETE FROM identity.security_events WHERE "UserId" = ANY({userIds}) OR "TargetId" = ANY({userIds})
                OR "SessionId" IN (SELECT "Id" FROM identity.refresh_sessions WHERE "UserId" = ANY({userIds}));
            """, cancellation);
    }
}
