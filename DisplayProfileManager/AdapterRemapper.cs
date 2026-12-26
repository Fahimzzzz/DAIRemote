namespace DisplayProfileManager;

// Windows can assign new adapter IDs after a restart. These methods update a saved profile in place.
internal static class AdapterRemapper
{
    /// <summary>Takes the current adapter LowPart for each path with the same source and target IDs.</summary>
    public static void RemapByPathId(
        DisplayConfig.DISPLAYCONFIG_PATH_INFO[] paths,
        DisplayConfig.DISPLAYCONFIG_MODE_INFO[] modes,
        DisplayConfig.DISPLAYCONFIG_PATH_INFO[] currentPaths)
    {
        for (int p = 0; p < paths.Length; p++)
        {
            for (int c = 0; c < currentPaths.Length; c++)
            {
                if (paths[p].sourceInfo.id == currentPaths[c].sourceInfo.id &&
                    paths[p].targetInfo.id == currentPaths[c].targetInfo.id)
                {
                    paths[p].sourceInfo.adapterId.LowPart = currentPaths[c].sourceInfo.adapterId.LowPart;
                    paths[p].targetInfo.adapterId.LowPart = currentPaths[c].targetInfo.adapterId.LowPart;
                    break;
                }
            }
        }

        // Carry the new IDs over to each target mode and its source mode.
        for (int t = 0; t < modes.Length; t++)
        {
            for (int p = 0; p < paths.Length; p++)
            {
                if (modes[t].id != paths[p].targetInfo.id ||
                    modes[t].infoType != DisplayConfig.DISPLAYCONFIG_MODE_INFO_TYPE.DISPLAYCONFIG_MODE_INFO_TYPE_TARGET)
                {
                    continue;
                }

                for (int s = 0; s < modes.Length; s++)
                {
                    if (modes[s].id == paths[p].sourceInfo.id &&
                        modes[s].adapterId.LowPart == modes[t].adapterId.LowPart &&
                        modes[s].infoType == DisplayConfig.DISPLAYCONFIG_MODE_INFO_TYPE.DISPLAYCONFIG_MODE_INFO_TYPE_SOURCE)
                    {
                        modes[s].adapterId.LowPart = paths[p].sourceInfo.adapterId.LowPart;
                        break;
                    }
                }

                modes[t].adapterId.LowPart = paths[p].targetInfo.adapterId.LowPart;
                break;
            }
        }
    }

    /// <summary>Fallback that matches monitors by friendly name.</summary>
    /// <remarks>
    /// Known defect, kept unchanged: saved names arrive Base64 encoded and current names are plain text,
    /// so named monitors never match.
    /// </remarks>
    public static void RemapByMonitorName(
        DisplayConfig.DISPLAYCONFIG_PATH_INFO[] paths,
        DisplayConfig.DISPLAYCONFIG_MODE_INFO[] modes,
        DisplayConfig.MonitorAdditionalInfo[] monitors,
        DisplayConfig.DISPLAYCONFIG_MODE_INFO[] currentModes,
        DisplayConfig.MonitorAdditionalInfo[] currentMonitors)
    {
        for (int m = 0; m < modes.Length; m++)
        {
            for (int c = 0; c < currentMonitors.Length; c++)
            {
                string? current = currentMonitors[c].monitorFriendlyDevice;
                string? saved = monitors[m].monitorFriendlyDevice;
                if (current == null || saved == null || !current.Equals(saved))
                {
                    continue;
                }

                DisplayConfig.LUID original = modes[m].adapterId;
                DisplayConfig.LUID replacement = currentModes[c].adapterId;

                for (int p = 0; p < paths.Length; p++)
                {
                    if (IsSame(paths[p].targetInfo.adapterId, original))
                    {
                        paths[p].targetInfo.adapterId = replacement;
                        paths[p].sourceInfo.adapterId = replacement;
                        paths[p].targetInfo.id = currentModes[c].id;
                    }
                }

                for (int other = 0; other < modes.Length; other++)
                {
                    if (IsSame(modes[other].adapterId, original))
                    {
                        modes[other].adapterId = replacement;
                    }
                }

                modes[m].adapterId = replacement;
                modes[m].id = currentModes[c].id;
                break;
            }
        }
    }

    private static bool IsSame(DisplayConfig.LUID a, DisplayConfig.LUID b) => a.LowPart == b.LowPart && a.HighPart == b.HighPart;
}