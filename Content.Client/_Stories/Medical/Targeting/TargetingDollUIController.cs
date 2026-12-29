using Content.Client.UserInterface.Systems.Gameplay;
using Content.Shared._Stories.Medical.BodyZones;
using Content.Shared._Stories.Medical.Targeting;
using JetBrains.Annotations;
using Robust.Client.GameObjects;
using Robust.Client.Player;
using Robust.Client.UserInterface.Controllers;
using Robust.Shared.Timing;

namespace Content.Client._Stories.Medical.Targeting;

[UsedImplicitly]
public sealed partial class TargetingDollUIController : UIController, IOnSystemChanged<TargetingSystem>
{
    [Dependency] private IEntityManager _entMan = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IGameTiming _timing = default!;

    private readonly List<Entity<LimbDamageComponent>> _limbBuffer = new();
    private readonly Dictionary<BodyZone, LimbDamageComponent> _limbMap = new();
    private TargetingDollControl? _control;
    private float _accumulator;
    private BodyZone? _pendingZone;
    private TimeSpan _pendingUntil;

    public override void Initialize()
    {
        base.Initialize();

        var gameplayStateLoad = UIManager.GetUIController<GameplayStateLoadController>();
        gameplayStateLoad.OnScreenLoad += OnScreenLoad;
        gameplayStateLoad.OnScreenUnload += OnScreenUnload;
    }

    private void OnScreenLoad()
    {
        _control = UIManager.GetActiveUIWidgetOrNull<TargetingDollControl>();
        if (_control == null)
            return;

        _control.EnsureTextures(_entMan.System<SpriteSystem>());
        _control.OnZoneSelected += OnZoneSelected;
    }

    private void OnScreenUnload()
    {
        if (_control == null)
            return;

        _control.OnZoneSelected -= OnZoneSelected;
        _control = null;
    }

    public void OnSystemLoaded(TargetingSystem system)
    {
    }

    public void OnSystemUnloaded(TargetingSystem system)
    {
    }

    public override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);

        _accumulator += args.DeltaSeconds;
        if (_accumulator < 0.2f)
            return;

        _accumulator = 0f;

        var control = _control ?? UIManager.GetActiveUIWidgetOrNull<TargetingDollControl>();
        if (control == null)
            return;

        if (_player.LocalEntity is not { } local ||
            !_entMan.TryGetComponent<StoriesTargetingComponent>(local, out var targeting))
        {
            control.Visible = false;
            return;
        }

        control.EnsureTextures(_entMan.System<SpriteSystem>());
        control.Visible = true;
        _limbBuffer.Clear();
        _limbMap.Clear();
        _entMan.System<LocalizedBodySystem>().GetLimbs(local, _limbBuffer);
        foreach (var limb in _limbBuffer)
        {
            _limbMap[limb.Comp.Zone] = limb.Comp;
        }

        if (_pendingZone != null && (targeting.SelectedZone == _pendingZone || _timing.CurTime >= _pendingUntil))
            _pendingZone = null;

        control.UpdateState(GetEffectiveZone(targeting.SelectedZone), _limbMap);
    }

    public BodyZone GetEffectiveZone(BodyZone current)
    {
        return _pendingZone != null && _timing.CurTime < _pendingUntil
            ? _pendingZone.Value
            : current;
    }

    public void SelectZone(BodyZone zone)
    {
        _pendingZone = zone;
        _pendingUntil = _timing.CurTime + TimeSpan.FromSeconds(0.4);

        var control = _control ?? UIManager.GetActiveUIWidgetOrNull<TargetingDollControl>();
        control?.SetSelectedZone(zone);

        _entMan.RaisePredictiveEvent(new SetTargetZoneEvent(zone));
    }

    private void OnZoneSelected(BodyZone zone)
    {
        SelectZone(zone);
    }
}
