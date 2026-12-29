namespace Content.Shared._Stories.Medical.Bleeding;

[ByRefEvent]
public record struct BleedAttemptEvent(bool Internal, bool Cancelled = false);

[ByRefEvent]
public record struct BleedTickEvent(float Amount, bool Internal, bool Handled = false);
