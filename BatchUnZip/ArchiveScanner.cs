using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace BatchUnZip;

internal static class ArchiveScanner
{
    private static readonly HashSet<string> SupportedExtensions =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ".zip",
            ".001",
            ".7z",
            ".rar",
            ".xz",
            ".tar"
        };

    // 匹配 .partN.rar 其中 N >= 2（排除后续分卷，仅保留 part1 和纯 .rar），避免解压流程冲突
    private static readonly Regex RarTrailingVolume = new(
        @"\.part([2-9]\d*|[1-9]\d+)\.rar$",RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static string[] ScanArchives(string[] rootDirs)
    {
        return rootDirs
            .SelectMany(dir => Directory.EnumerateFiles(
                dir, "*", SearchOption.AllDirectories))
            .Where(IsSupportedArchive)
            .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private static bool IsSupportedArchive(string file)
    {
        string ext = Path.GetExtension(file);
        if (!SupportedExtensions.Contains(ext))
            return false;

        // .rar 扩展名需排除后续分卷（part2.rar 及以上）
        if (ext.Equals(".rar", StringComparison.OrdinalIgnoreCase))
            return !RarTrailingVolume.IsMatch(file);

        return true;
    }
}