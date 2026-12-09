using Content.Shared.Chat;
// Stories-Xenocult-Start
using Content.Shared.Radio;
// Stories-Xenocult-End
using Robust.Shared.Player;
using static Content.Server.Chat.Systems.ChatSystem;

namespace Content.Server._RMC14.Chat.Chat;

[ByRefEvent]
// Stories-Xenocult-Start
public readonly record struct ChatMessageAfterGetRecipientsEvent(
    Dictionary<ICommonSession, ICChatRecipientData> Recipients,
    ChatChannel Channel,
    RadioChannelPrototype? RadioChannel = null);
// Stories-Xenocult-End
