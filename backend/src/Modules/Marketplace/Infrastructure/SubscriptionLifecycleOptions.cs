namespace Konaki.Marketplace.Infrastructure;

public sealed class SubscriptionLifecycleOptions
{
    public int GraceDays { get; set; } = 3;
    public int[]? ReminderDays { get; set; }
    public bool SendReminders { get; set; } = true;
}
