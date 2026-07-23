using System;
using System.IO;
using System.Text.RegularExpressions;

namespace BatchUnZip;

internal static class ArchiveCleaner
{
    public static void DeleteArchiveSet(string archiveFile)
    {
        string ext = Path.GetExtension(archiveFile);

        if (ext.Equals(".zip",StringComparison.OrdinalIgnoreCase))
        {
            DeleteZipVolumes(archiveFile);
        }
        else if (ext.Equals(".001",StringComparison.OrdinalIgnoreCase))
        {
            DeleteNumericVolumes(archiveFile);
        }
        else if (ext.Equals(".rar",StringComparison.OrdinalIgnoreCase))
        {
            DeleteRarVolumes(archiveFile);
        }
        else
        {
            TryDelete(archiveFile,out _);
        }
    }

    /// <summary>
    /// 删除 zip 及其全部分卷文件（.z01, .z02, ...），
    /// 按自增序号逐个尝试删除，直至某个分卷不存在为止。
    /// </summary>
    private static void DeleteZipVolumes(string archiveFile)
    {
        // 1. 先删 zip 本身
        TryDelete(archiveFile, out _);

        // 2. 逐分卷删除
        string dir = Path.GetDirectoryName(archiveFile) ?? ".";
        string baseName = Path.GetFileNameWithoutExtension(archiveFile);

        for (int i = 1; ; i++)
        {
            // z01-z99 两位补零，z100 起直接拼接
            string ext = i <= 99 ? $"z{i:D2}" : $"z{i}";
            string volumePath = Path.Combine(dir, $"{baseName}.{ext}");

            if (!File.Exists(volumePath))
                break;

            TryDelete(volumePath, out _);
        }
    }

    /// <summary>
    /// 删除通用数字分卷（.001, .002, ...），
    /// 从 001 起自增，文件不存在即停止。
    /// </summary>
    private static void DeleteNumericVolumes(string archiveFile)
    {
        string dir = Path.GetDirectoryName(archiveFile) ?? ".";
        string baseName = Path.GetFileNameWithoutExtension(archiveFile);

        for (int i = 1; ; i++)
        {
            // 001–999 三位补零，1000 起自然增长
            string ext = i <= 999 ? $"{i:D3}" : i.ToString();
            string volumePath = Path.Combine(dir, $"{baseName}.{ext}");

            if (!File.Exists(volumePath))
                break;

            TryDelete(volumePath, out _);
        }
    }
    
    /// <summary>
    /// 删除 RAR 及其全部分卷文件（.part1.rar, .part2.rar, ...），
    /// 从 part1 起自增，文件不存在即停止。
    /// </summary>
    private static void DeleteRarVolumes(string archiveFile)
    {
        // 1. 先删主 .rar 文件（单文件 or 分卷part1）
        TryDelete(archiveFile, out _);

        // 2. 逐分卷删除
        string dir = Path.GetDirectoryName(archiveFile) ?? ".";
        string baseName = Path.GetFileNameWithoutExtension(archiveFile);

        for (int i = 2; ; i++)//由于part1.rar已删除，此处从2开始检查
        {
            string volumePath = Path.Combine(dir, $"{baseName}.part{i}.rar");

            if (!File.Exists(volumePath))
                break;

            TryDelete(volumePath, out _);
        }
    }

    /// <summary>
    /// 安全删除文件，内部处理文件不存在和所有异常。
    /// </summary>
    /// <param name="path">要删除的文件路径</param>
    /// <param name="error">失败时输出错误信息，成功时为 null</param>
    /// <returns>删除成功或文件本就不存在时返回 true，否则 false</returns>
    private static bool TryDelete(string path, out string? error)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);

            error = null;
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }
}