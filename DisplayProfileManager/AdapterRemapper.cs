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
        // Index of the current paths keyed by source id + target id. TryAdd keeps the
        // first match
        Dictionary<ulong, int> currentByPair = new(currentPaths.Length);
        for (int c = 0; c < currentPaths.Length; c++)
        {
            currentByPair.TryAdd(PathKey(ref currentPaths[c]), c);
        }

        for (int p = 0; p < paths.Length; p++)
        {
            if (!currentByPair.TryGetValue(PathKey(ref paths[p]), out int c))
            {
                continue;
            }

            paths[p].sourceInfo.adapterId.LowPart = currentPaths[c].sourceInfo.adapterId.LowPart;
            paths[p].targetInfo.adapterId.LowPart = currentPaths[c].targetInfo.adapterId.LowPart;
        }

        // Index of the saved paths by target id, first-wins.
        Dictionary<uint, int> pathByTargetId = new(paths.Length);
        for (int p = 0; p < paths.Length; p++)
        {
            pathByTargetId.TryAdd(paths[p].targetInfo.id, p);
        }

        // Carry the new IDs over to each target mode and its source mode.
        for (int t = 0; t < modes.Length; t++)
        {
            if (modes[t].infoType != DisplayConfig.DISPLAYCONFIG_MODE_INFO_TYPE.DISPLAYCONFIG_MODE_INFO_TYPE_TARGET)
            {
                continue;
            }

            if (!pathByTargetId.TryGetValue(modes[t].id, out int p))
            {
                continue;
            }

            uint sourceId = paths[p].sourceInfo.id;
            // Read live: an earlier pass may already have replaced this mode's adapter.
            uint targetLowPart = modes[t].adapterId.LowPart;

            for (int s = 0; s < modes.Length; s++)
            {
                if (modes[s].infoType == DisplayConfig.DISPLAYCONFIG_MODE_INFO_TYPE.DISPLAYCONFIG_MODE_INFO_TYPE_SOURCE &&
                    modes[s].id == sourceId &&
                    modes[s].adapterId.LowPart == targetLowPart)
                {
                    modes[s].adapterId.LowPart = paths[p].sourceInfo.adapterId.LowPart;
                    break;
                }
            }

            modes[t].adapterId.LowPart = paths[p].targetInfo.adapterId.LowPart;
        }
    }

    // Keyed by reference instead of copying it.
    private static ulong PathKey(ref DisplayConfig.DISPLAYCONFIG_PATH_INFO path) =>
        (ulong)path.sourceInfo.id << 32 | path.targetInfo.id;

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