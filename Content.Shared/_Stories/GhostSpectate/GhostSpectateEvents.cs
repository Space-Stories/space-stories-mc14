namespace Content.Shared._Stories.GhostSpectate;

[ByRefEvent]
public readonly record struct ViewedEntityChangedEvent(EntityUid? OldEntity, EntityUid? NewEntity);
