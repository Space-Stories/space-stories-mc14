using Content.Client.Administration.Managers;
using Content.Shared.Administration;
using Content.Shared.CCVar;
using Robust.Client;
using Robust.Client.UserInterface;
using Robust.Shared.Configuration;

namespace Content.Client.DebugMon;

/// <summary>
/// This handles preventing certain debug monitors from being usable by non-admins.
/// </summary>
internal sealed partial class DebugMonitorManager
{
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IClientAdminManager _admin = default!;
    [Dependency] private IUserInterfaceManager _userInterface = default!;
    [Dependency] private IBaseClient _baseClient = default!;

    public void FrameUpdate()
    {
        // Stoires-DebugMonitors-Start
        if (_baseClient.RunLevel == ClientRunLevel.InGame && !_admin.IsActive())
        {
            if (_cfg.GetCVar(CCVars.DebugCoordinatesAdminOnly))
            {
                _userInterface.DebugMonitors.SetMonitor(DebugMonitor.Coords, false);
            }

            _userInterface.DebugMonitors.SetMonitor(DebugMonitor.Time, false);
        }
        // Stoires-DebugMonitors-End

        // Stories-ProductionProfiler-Start
        if (_baseClient.RunLevel == ClientRunLevel.InGame && !_admin.HasFlag(AdminFlags.Debug))
        {
            _userInterface.DebugMonitors.SetMonitor(DebugMonitor.Prof, false);
        }
        // Stories-ProductionProfiler-End
    }
}
