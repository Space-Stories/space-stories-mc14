using System.Numerics;
using Content.Server._RMC14.Dropship;
using Content.Server.Chat.Systems;
using Content.Server.Explosion.Components;
using Content.Server.Explosion.EntitySystems;
using Content.Server.Popups;
using Content.Shared._RMC14.Areas;
using Content.Shared._RMC14.Map;
using Content.Shared._RMC14.Mortar;
using Content.Shared._RMC14.Rules;
using Content.Shared._RMC14.Rangefinder;
using Content.Shared.Maps;
using Robust.Server.Containers;
using Robust.Shared.Map;
using Robust.Shared.Random;
using Robust.Shared.Timing;
using static Content.Shared.Popups.PopupType;

namespace Content.Server._RMC14.Mortar;

public sealed partial class MortarSystem : SharedMortarSystem
{
    [Dependency] private AreaSystem _area = default!;
    [Dependency] private ContainerSystem _container = default!;
    [Dependency] private DropshipSystem _dropship = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private RMCMapSystem _rmcMap = default!;
    [Dependency] private RMCPlanetSystem _rmcPlanet = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private TriggerSystem _trigger = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ProjectileGrenadeComponent, MortarShellLandEvent>(OnProjectileGrenadeLand);
    }

    private void OnProjectileGrenadeLand(Entity<ProjectileGrenadeComponent> shell, ref MortarShellLandEvent args)
    {
        _trigger.Trigger(shell, args.User);
    }

    protected override bool CanLoadPopup(
        Entity<MortarComponent> mortar,
        Entity<MortarShellComponent> shell,
        EntityUid user,
        out TimeSpan travelTime,
        out MapCoordinates coordinates)
    {
        travelTime = default;
        coordinates = default;
        if (!HasSkillPopup(mortar, user, false))
            return false;

        if (!mortar.Comp.Deployed)
        {
            _popup.PopupEntity(Loc.GetString("rmc-mortar-not-deployed", ("mortar", mortar)), user, user, SmallCaution);
            return false;
        }


        // Stories-MortarFix-Start
        if (mortar.Comp.LoadingShell != null && mortar.Comp.LoadingShell != shell.Owner)
        {
            _popup.PopupEntity(Loc.GetString("rmc-mortar-shell-busy", ("mortar", mortar)), user, user, SmallCaution);
            return false;
        }
        // Stories-MortarFix-End

        var time = _timing.CurTime;
        if (time < mortar.Comp.LastFiredAt + mortar.Comp.FireDelay)
        {
            _popup.PopupEntity(Loc.GetString("rmc-mortar-fire-cooldown", ("mortar", mortar)), user, user, SmallCaution);
            return false;
        }

        var mortarCoordinates = _transform.GetMapCoordinates(mortar);

        // Get target coordinates based on targeting mode
        if (!TryGetTargetCoordinates(mortar, mortarCoordinates, user, out coordinates))
        {
            return false;
        }

        // Validate target coordinates
        if (!ValidateTargetCoordinates(mortar, shell, coordinates, mortarCoordinates, user, out travelTime))
        {
            return false;
        }

        // Stories-Mortar-Azimuth-Fix-Start
        // // Apply random offset
        // ApplyRandomOffset(mortar, ref coordinates);
        // Stories-Mortar-Azimuth-Fix-End

        // Check container capacity
        if (!CheckContainerCapacity(mortar, shell, user))
        {
            return false;
        }

        return true;
    }

    private bool TryGetTargetCoordinates(Entity<MortarComponent> mortar, MapCoordinates mortarCoordinates, EntityUid user, out MapCoordinates coordinates)
    {

        coordinates = default;

        if (mortar.Comp.Target.Y < mortar.Comp.MinTarget)
        {
            _popup.PopupEntity(
                Loc.GetString("rmc-mortar-not-aimed", ("mortar", mortar)),
                user, user, SmallCaution);
            return false;
        }

        var azimuth = (
            (mortar.Comp.Target.X + mortar.Comp.Dial.X) % 360 + 360
        ) % 360;

        var elevation = Math.Clamp(
            mortar.Comp.Target.Y + mortar.Comp.Dial.Y,
            mortar.Comp.MinTarget,
            mortar.Comp.MaxTarget);

        var elevationRadians = elevation * (MathF.PI / 180f);

        var range = mortar.Comp.MaximumRange *
                    MathF.Sin(2f * elevationRadians);

        var directionRadians = (90f - azimuth) * (MathF.PI / 180f);

        var direction = new Vector2(
            MathF.Cos(directionRadians),
            MathF.Sin(directionRadians));

        coordinates = mortarCoordinates.Offset(direction * range);

        return true;
        // Stories-Mortar-Azimuth-Fix-End
    }

    protected override bool ValidateTargetCoordinates(Entity<MortarComponent> mortar, Entity<MortarShellComponent>? shell, MapCoordinates coordinates, MapCoordinates mortarCoordinates, EntityUid? user, out TimeSpan travelTime)
    {
        travelTime = default;

        // Stories-Mortar-Azimuth-Fix-Start
        if (_rmcPlanet.IsOnPlanet(coordinates))
        {
            if (shell != null)
            {
                var elevation = Math.Clamp(
                    mortar.Comp.Target.Y + mortar.Comp.Dial.Y,
                    mortar.Comp.MinTarget,
                    mortar.Comp.MaxTarget);

                var normalizedElevation =
                    (float)(elevation - mortar.Comp.MinTarget) /
                    (mortar.Comp.MaxTarget - mortar.Comp.MinTarget);

                var flightTime = 3f + normalizedElevation * 7f;

                travelTime = TimeSpan.FromSeconds(flightTime);
            }
        }
        else
        {
            if (!_dropship.AnyHijacked())
            {
                if (user != null)
                    _popup.PopupEntity(
                        Loc.GetString("rmc-mortar-bad-idea"),
                        user.Value, user.Value, SmallCaution);

                return false;
            }

            travelTime = shell?.Comp.WarshipTravelDelay ?? default;
        }

        // Stories-Mortar-Azimuth-Fix-End

        // Check range
        var distance = (mortarCoordinates.Position - coordinates.Position).Length();
        if (distance < mortar.Comp.MinimumRange)
        {
            if (user != null)
                _popup.PopupEntity(Loc.GetString("rmc-mortar-target-too-close"), user.Value, user.Value, SmallCaution);
            return false;
        }

        if (distance > mortar.Comp.MaximumRange)
        {
            if (user != null)
                _popup.PopupEntity(Loc.GetString("rmc-mortar-target-too-far"), user.Value, user.Value, SmallCaution);
            return false;
        }

        // Check tile validity
        if (!_rmcMap.TryGetTileDef(coordinates, out var def) ||
            def.ID == ContentTileDefinition.SpaceID)
        {
            if (user != null)
                _popup.PopupEntity(Loc.GetString("rmc-mortar-target-not-area"), user.Value, user.Value, SmallCaution);
            return false;
        }

        // Check area validity
        if (!_area.TryGetArea(coordinates, out var area, out _))
        {
            if (user != null)
                _popup.PopupEntity(Loc.GetString("rmc-mortar-target-not-area"), user.Value, user.Value, SmallCaution);
            return false;
        }

        if (area.Value.Comp.LandingZone)
        {
            if (user != null)
                _popup.PopupEntity(Loc.GetString("rmc-mortar-target-is-lz"), user.Value, user.Value, SmallCaution);
            return false;
        }

        if (!_area.CanMortarFire(_transform.ToCoordinates(coordinates)))
        {
            if (user != null)
                _popup.PopupEntity(Loc.GetString("rmc-mortar-target-covered"), user.Value, user.Value, SmallCaution);
            return false;
        }

        return true;
    }


    private bool CheckContainerCapacity(Entity<MortarComponent> mortar, Entity<MortarShellComponent> shell, EntityUid user)
    {
        if (_container.TryGetContainer(mortar, mortar.Comp.ContainerId, out var container))
        {
            // Stories-MortarFix-Start
            foreach (var contained in container.ContainedEntities)
            {
                if (!HasComp<ActiveMortarShellComponent>(contained))
                {
                    _popup.PopupClient(Loc.GetString("rmc-mortar-cant-insert", ("shell", shell), ("mortar", mortar)), user, user, SmallCaution);
                    return false;
                }
            }

            if (!_container.CanInsert(shell, container))
            {
                _popup.PopupClient(Loc.GetString("rmc-mortar-cant-insert", ("shell", shell), ("mortar", mortar)), user, user, SmallCaution);
                return false;
            }
            // Stories-MortarFix-End
        }

        return true;
    }

}
