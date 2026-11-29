namespace Konaki.Marketplace.Domain;

public sealed class MarketplaceBooking
{
    public Guid Id { get; set; }
    public Guid QuotationId { get; set; }
    public Quotation Quotation { get; set; } = null!;
    public Guid JobId { get; set; }
    public CustomerJob Job { get; set; } = null!;
    public Guid ProviderId { get; set; }
    public ProviderProfile Provider { get; set; } = null!;
    public DateTime? ProposedAt { get; set; }
    public DateTime? ConfirmedAt { get; set; }
    public int Version { get; set; } = 1;
    public DateTime? RescheduleAt { get; set; }
    public bool? RescheduleByCustomer { get; set; }
    public DateTime? CompletionRequestedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public DateTime? CancelledAt { get; set; }
    public bool? CancelledByCustomer { get; set; }
    public string? CancellationReason { get; set; }
    public int DurationMinutes { get; set; } = 60;
    public int BufferMinutes { get; set; }
    public string Status { get; set; } = "AwaitingSchedule";
}

public sealed class AwardNotice
{
    public Guid JobId { get; set; }
    public Guid AccountId { get; set; }
    public bool Selected { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ReadAt { get; set; }
    public DateTime EmailReadyAt { get; set; }
    public string EmailStatus { get; set; } = "Pending";
    public int Attempts { get; set; }
}

public sealed class ProviderCalendar
{
    public Guid ProviderId { get; set; }
    public int DurationMinutes { get; set; }
    public int NoticeMinutes { get; set; }
    public int BufferMinutes { get; set; }
    public DateTime[] Opens { get; set; } = [];
    public DateTime[] Closes { get; set; } = [];
}

public sealed class BookingReminder
{
    public Guid BookingId { get; set; }
    public DateTime AppointmentAt { get; set; }
    public bool Customer { get; set; }
    public DateTime ReadyAt { get; set; }
    public int Attempts { get; set; }
    public string Status { get; set; } = "Pending";
}

public sealed class BookingReview
{
    public Guid BookingId { get; set; }
    public MarketplaceBooking Booking { get; set; } = null!;
    public int Rating { get; set; }
    public string Comment { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public string? Response { get; set; }
}
