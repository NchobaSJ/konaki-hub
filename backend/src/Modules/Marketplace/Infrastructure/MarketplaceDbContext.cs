using Konaki.Marketplace.Domain;
using Microsoft.EntityFrameworkCore;

namespace Konaki.Marketplace.Infrastructure;

public sealed class MarketplaceDbContext(DbContextOptions<MarketplaceDbContext> options) : DbContext(options)
{
    public DbSet<ProviderProfile> Providers => Set<ProviderProfile>();
    public DbSet<JobContact> JobContacts => Set<JobContact>();
    public DbSet<ContactReveal> ContactReveals => Set<ContactReveal>();
    public DbSet<CustomerJob> Jobs => Set<CustomerJob>();
    public DbSet<ProviderCalendar> ProviderCalendars => Set<ProviderCalendar>();
    public DbSet<BookingReminder> BookingReminders => Set<BookingReminder>();
    public DbSet<BookingReview> BookingReviews => Set<BookingReview>();
    public DbSet<MarketplaceBooking> Bookings => Set<MarketplaceBooking>();
    public DbSet<AwardNotice> AwardNotices => Set<AwardNotice>();
    public DbSet<MarketplaceNotification> Notifications => Set<MarketplaceNotification>();
    public DbSet<QuotationVersion> QuotationVersions => Set<QuotationVersion>();
    public DbSet<Quotation> Quotations => Set<Quotation>();
    public DbSet<ProfileVisit> ProfileVisits => Set<ProfileVisit>();

    public DbSet<MarketplacePhoto> Photos => Set<MarketplacePhoto>();

    public DbSet<ProviderVerification> Verifications => Set<ProviderVerification>();

    public DbSet<ProviderOffering> Offerings => Set<ProviderOffering>();

    public DbSet<JobPublishedEvent> JobPublishedEvents => Set<JobPublishedEvent>();
    public DbSet<JobMatch> JobMatches => Set<JobMatch>();

    public DbSet<DailyProfileViews> DailyViews => Set<DailyProfileViews>();
    public DbSet<QuotationUsage> QuotationUsage => Set<QuotationUsage>();
    public DbSet<SubscriptionMessage> SubscriptionMessages => Set<SubscriptionMessage>();
    public DbSet<BillingPlan> BillingPlans => Set<BillingPlan>();
    public DbSet<SubscriptionTerm> SubscriptionTerms => Set<SubscriptionTerm>();
    public DbSet<SubscriptionNotice> SubscriptionNotices => Set<SubscriptionNotice>();

    public DbSet<SimulatedCheckout> Checkouts => Set<SimulatedCheckout>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.HasDefaultSchema("marketplace");
        model.Entity<MarketplaceNotification>(table =>
        {
            table.ToTable("marketplace_notices", "notifications");
            table.HasIndex(row => new { row.AccountId, row.ReadAt, row.CreatedAt });
            table.HasIndex(row => row.JobId);
        });
        model.Entity<ProviderProfile>(table =>
        {
            table.ToTable("providers");
            table.Property(row => row.Status).IsConcurrencyToken();
            table.HasIndex(row => row.OwnerId).IsUnique();
            table.HasIndex(row => row.Slug).IsUnique();
            table.HasIndex(row => new { row.Status, row.District, row.Category });
        });
        model.Entity<CustomerJob>(table =>
        {
            table.ToTable("jobs", mapping => mapping.HasCheckConstraint("CK_Jobs_RequestTarget", """
                ("TargetProviderId" IS NULL AND "ListingId" IS NULL AND "RequestType" IS NULL)
                OR ("TargetProviderId" IS NOT NULL AND "RequestType" IS NOT NULL
                    AND "RequestType" IN ('Quotation', 'Booking', 'Custom'))
                """));
            table.HasOne(row => row.TargetProvider).WithMany().HasForeignKey(row => row.TargetProviderId).OnDelete(DeleteBehavior.Restrict);
            table.HasOne(row => row.Listing).WithMany().HasForeignKey(row => row.ListingId).OnDelete(DeleteBehavior.Restrict);
            table.HasIndex(row => new { row.TargetProviderId, row.CreatedAt });
            table.Property(row => row.Budget).HasPrecision(12, 2);
            table.HasIndex(row => new { row.Status, row.Category, row.District, row.Deadline });
            table.HasIndex(row => row.CustomerId);
        });
        model.Entity<JobContact>(table =>
        {
            table.ToTable("job_contacts");
            table.HasKey(row => row.JobId);
            table.HasOne<CustomerJob>().WithOne().HasForeignKey<JobContact>(row => row.JobId).OnDelete(DeleteBehavior.Cascade);
        });
        model.Entity<ContactReveal>(table =>
        {
            table.ToTable("contact_reveals");
            table.HasKey(row => new { row.ProviderId, row.JobId });
            table.HasOne<CustomerJob>().WithMany().HasForeignKey(row => row.JobId).OnDelete(DeleteBehavior.Cascade);
            table.HasOne<ProviderProfile>().WithMany().HasForeignKey(row => row.ProviderId).OnDelete(DeleteBehavior.Cascade);
        });
        model.Entity<Quotation>(table =>
        {
            table.ToTable("quotations");
            table.Property(row => row.Version).HasDefaultValue(1);
            table.Property(row => row.Amount).HasPrecision(12, 2);
            table.HasIndex(row => new { row.JobId, row.ProviderId }).IsUnique();
            table.HasIndex(row => row.JobId).IsUnique().HasFilter(""" "Status" = 'Accepted' """);
            table.HasOne<CustomerJob>().WithMany().HasForeignKey(row => row.JobId);
            table.HasOne<ProviderProfile>().WithMany().HasForeignKey(row => row.ProviderId);
        });
        model.Entity<MarketplaceBooking>(table =>
        {
            table.ToTable("bookings");
            table.Property(row => row.DurationMinutes).HasDefaultValue(60);
            table.HasIndex(row => new { row.ProviderId, row.Status, row.ProposedAt });
            table.Property(row => row.Version).HasDefaultValue(1);
            table.HasIndex(row => row.JobId).IsUnique();
            table.HasOne(row => row.Job).WithMany().HasForeignKey(row => row.JobId).OnDelete(DeleteBehavior.Restrict);
            table.HasOne(row => row.Quotation).WithMany().HasForeignKey(row => row.QuotationId).OnDelete(DeleteBehavior.Restrict);
            table.HasOne(row => row.Provider).WithMany().HasForeignKey(row => row.ProviderId).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<ProviderCalendar>(table =>
        {
            table.ToTable("provider_calendars");
            table.HasKey(row => row.ProviderId);
            table.HasOne<ProviderProfile>().WithOne().HasForeignKey<ProviderCalendar>(row => row.ProviderId).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<BookingReminder>(table =>
        {
            table.ToTable("booking_reminders", "notifications");
            table.HasKey(row => new { row.BookingId, row.AppointmentAt, row.Customer });
            table.HasIndex(row => new { row.Status, row.ReadyAt });
            table.HasOne<MarketplaceBooking>().WithMany().HasForeignKey(row => row.BookingId).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<BookingReview>(table =>
        {
            table.ToTable("booking_reviews");
            table.HasKey(row => row.BookingId);
            table.HasOne(row => row.Booking).WithOne().HasForeignKey<BookingReview>(row => row.BookingId).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<AwardNotice>(table =>
        {
            table.ToTable("award_notices", "notifications");
            table.HasKey(row => new { row.JobId, row.AccountId });
            table.HasIndex(row => new { row.EmailStatus, row.EmailReadyAt });
            table.HasIndex(row => new { row.AccountId, row.CreatedAt });
            table.HasOne<CustomerJob>().WithMany().HasForeignKey(row => row.JobId).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<QuotationVersion>(table =>
        {
            table.ToTable("quotation_versions");
            table.HasKey(row => new { row.QuotationId, row.Version });
            table.Property(row => row.Amount).HasPrecision(12, 2);
            table.HasOne<Quotation>().WithMany().HasForeignKey(row => row.QuotationId).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<MarketplacePhoto>(table =>
        {
            table.ToTable("photos", mapping => mapping.HasCheckConstraint("CK_Photos_Parent",
                """("ProviderId" IS NOT NULL AND "JobId" IS NULL) OR ("ProviderId" IS NULL AND "JobId" IS NOT NULL)"""));
            table.HasOne<ProviderProfile>().WithMany().HasForeignKey(row => row.ProviderId).OnDelete(DeleteBehavior.Restrict);
            table.HasOne<CustomerJob>().WithMany().HasForeignKey(row => row.JobId).OnDelete(DeleteBehavior.Restrict);
            table.HasIndex(row => new { row.ProviderId, row.Purpose, row.DeletedAt });
            table.HasIndex(row => new { row.JobId, row.DeletedAt });
            table.HasIndex(row => new { row.Status, row.CreatedAt });
        });
        model.Entity<ProviderVerification>(table =>
        {
            table.ToTable("provider_verifications");
            table.HasOne<ProviderProfile>().WithMany().HasForeignKey(row => row.ProviderId).OnDelete(DeleteBehavior.Restrict);
            table.HasIndex(row => row.ProviderId).IsUnique().HasFilter(""" "Status" = 'Pending' """);
            table.HasIndex(row => new { row.OwnerId, row.SubmittedAt });
            table.HasIndex(row => new { row.EmailSentAt, row.RetryEmailAt, row.ReviewedAt });
        });
        model.Entity<ProviderOffering>(table =>
        {
            table.ToTable("offerings");
            table.HasOne(row => row.Provider).WithMany().HasForeignKey(row => row.ProviderId).OnDelete(DeleteBehavior.Restrict);
            table.Property(row => row.Price).HasPrecision(12, 2);
            table.HasIndex(row => new { row.Kind, row.Status, row.Category, row.UpdatedAt });
            table.HasIndex(row => new { row.ProviderId, row.Kind, row.Status });
        });
        model.Entity<JobPublishedEvent>(table =>
        {
            table.ToTable("job_published_outbox");
            table.HasKey(row => row.JobId);
            table.HasOne(row => row.Job).WithMany().HasForeignKey(row => row.JobId).OnDelete(DeleteBehavior.Restrict);
            table.HasIndex(row => new { row.FinishedAt, row.ReadyAt });
        });
        model.Entity<JobMatch>(table =>
        {
            table.ToTable("job_matches", "notifications");
            table.HasKey(row => new { row.JobId, row.ProviderId });
            table.HasOne(row => row.Job).WithMany().HasForeignKey(row => row.JobId).OnDelete(DeleteBehavior.Restrict);
            table.HasOne(row => row.Provider).WithMany().HasForeignKey(row => row.ProviderId).OnDelete(DeleteBehavior.Restrict);
            table.HasIndex(row => new { row.ProviderId, row.CreatedAt });
            table.HasIndex(row => new { row.EmailStatus, row.EmailReadyAt });
        });
        model.Entity<DailyProfileViews>(table =>
        {
            table.ToTable("daily_profile_views");
            table.HasKey(row => new { row.ProviderId, row.Day });
            table.HasOne<ProviderProfile>().WithMany().HasForeignKey(row => row.ProviderId).OnDelete(DeleteBehavior.Cascade);
        });
        model.Entity<QuotationUsage>(table =>
        {
            table.ToTable("quotation_usage");
            table.HasKey(row => row.QuotationId);
            table.HasIndex(row => new { row.ProviderId, row.Direct, row.CreatedAt });
            table.HasOne<ProviderProfile>().WithMany().HasForeignKey(row => row.ProviderId).OnDelete(DeleteBehavior.Cascade);
        });
        model.Entity<SubscriptionMessage>(table =>
        {
            table.ToTable("subscription_messages", "notifications");
            table.HasIndex(row => new { row.CompletedAt, row.ReadyAt });
            table.HasOne<ProviderProfile>().WithMany().HasForeignKey(row => row.ProviderId).OnDelete(DeleteBehavior.Cascade);
        });
        model.Entity<BillingPlan>(table =>
        {
            table.ToTable("plans", "billing");
            table.HasKey(row => row.Code);
            table.Property(row => row.MonthlyPrice).HasPrecision(12, 2);
            table.HasData(
                new BillingPlan { Code = "Free", Name = "Free Forever", CategoryLimit = 1, ListingLimit = 2, PortfolioLimit = 6, DirectQuoteLimit = 3, BidLimit = 0, ProfileAnalytics = true },
                new BillingPlan { Code = "Basic", Name = "Starter", MonthlyPrice = 30m, CategoryLimit = 3, ListingLimit = 15, PortfolioLimit = 30, BidLimit = 15, ProfileAnalytics = true },
                new BillingPlan { Code = "Pro", Name = "Pro", MonthlyPrice = 70m, PortfolioLimit = 100, ContactReveal = true, ProfileAnalytics = true, MatchingEmail = true, MatchingInApp = true },
                new BillingPlan { Code = "CategoryAddOn", Name = "Basic category add-on", MonthlyPrice = 25m, ExtraCategories = 2, Enabled = false });
        });
        model.Entity<SubscriptionTerm>(table =>
        {
            table.ToTable("subscription_terms", "billing");
            table.HasOne<ProviderProfile>().WithMany().HasForeignKey(row => row.ProviderId).OnDelete(DeleteBehavior.Restrict);
            table.HasIndex(row => new { row.ProviderId, row.StartsAt, row.EndsAt });
            table.HasIndex(row => row.EndsAt);
        });
        model.Entity<SubscriptionNotice>(table =>
        {
            table.ToTable("subscription_notices", "billing");
            table.HasKey(row => new { row.TermId, row.DaysBeforeEnd });
            table.HasOne<SubscriptionTerm>().WithMany().HasForeignKey(row => row.TermId).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<SimulatedCheckout>(table =>
        {
            table.ToTable("simulated_checkouts", "payments");
            table.HasOne<ProviderProfile>().WithMany().HasForeignKey(row => row.ProviderId).OnDelete(DeleteBehavior.Restrict);
            table.Property(row => row.Amount).HasPrecision(12, 2);
            table.HasIndex(row => new { row.ProviderId, row.IdempotencyKey }).IsUnique();
            table.HasIndex(row => row.ProviderId).IsUnique().HasFilter(""" "Status" = 'Pending' """);
            table.HasIndex(row => new { row.Status, row.ConfirmAt, row.ExpiresAt });
        });
        model.Entity<ProfileVisit>(table =>
        {
            table.ToTable("profile_visits");
            table.HasKey(row => new { row.ProviderId, row.VisitorHash });
            table.Property(row => row.VisitorHash).HasMaxLength(64);
            table.HasIndex(row => new { row.ProviderId, row.LastSeen });
            table.HasOne<ProviderProfile>().WithMany().HasForeignKey(row => row.ProviderId);
        });
    }
}
