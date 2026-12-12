using Content.Server.Antag;
using Content.Server.Antag.Components;
using Content.Server.GameTicking.Rules;
using Content.Shared._RMC14.Xenocult;

namespace Content.Server._RMC14.Xenocult;

[RegisterComponent, Access(typeof(XenocultRuleSystem))]
public sealed partial class XenocultRuleComponent : Component;

public sealed class XenocultRuleSystem : GameRuleSystem<XenocultRuleComponent>
{
    [Dependency] private readonly XenocultSystem _xenocult = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<XenocultRuleComponent, AfterAntagEntitySelectedEvent>(OnAntagSelected);
    }

    private void OnAntagSelected(Entity<XenocultRuleComponent> ent, ref AfterAntagEntitySelectedEvent args)
    {
        var isLeader = args.Def.MindRoles?.Contains("MindRoleXenocultLeader") == true;
        if (!_xenocult.TryGetLivingHive(out var hive))
        {
            Log.Error("Xenocult antag selection succeeded but no living Xeno hive exists.");
            return;
        }

        if (!_xenocult.TryAssignToHive(args.EntityUid, hive, isLeader, addMindRole: false))
            Log.Error($"Unable to bind selected Xenocult member {ToPrettyString(args.EntityUid)} to an active hive.");
    }
}
