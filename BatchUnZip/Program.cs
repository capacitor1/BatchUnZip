using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace BatchUnZip;

internal static class Program
{
    static int Main(string[] args)
    {
        Console.InputEncoding = Console.OutputEncoding = Encoding.UTF8;
        string? exePath = Path.GetDirectoryName(Environment.ProcessPath!);
        if(exePath == null) exePath = string.Empty;
        string passwordTable = Path.Combine(exePath,Path.GetFileNameWithoutExtension(Environment.ProcessPath!) + ".pswd");
        SevenZipExtractor.PasswordTable = File.Exists(passwordTable) ? [..File.ReadAllLines(passwordTable)] : [];//读取密码表，用于测试压缩包密码
        if (!File.Exists(Path.Combine(exePath,"7z.exe")))
        {
            Console.WriteLine("7-zip core not found.");
            return 4;
        }
        if (!File.Exists(Path.Combine(exePath,"UNISFindPswd.exe")))//密码查找核心引擎
        {
            Console.WriteLine("password lookup core not found.");
            return 4;
        }
        if (args.Length < 1)
        {
            Console.WriteLine("Usage:");
            Console.WriteLine("BatchUnZip <Directory> [Directory] ...");
            return 1;
        }

        string[] scanDirs = args
            .Select(Path.GetFullPath)
            .Where(dir =>
            {
                if (Directory.Exists(dir))
                    return true;

                Console.WriteLine($"Dir not exists: '{dir}'");
                return false;
            })
            .ToArray();

        if (scanDirs.Length == 0)
        {
            Console.Error.WriteLine("No dirs available.");
            return 2;
        }

        var archives = ArchiveScanner.ScanArchives(scanDirs);
        HashSet<string> failed = [];//失败文件集合，下一次处理时跳过。

        while(archives.Length > 0)
        {
            foreach (string archive in archives)
            {
                long session = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                string outputDir = $"{archive}.dec_temp_{session}";

                SevenZipExtractor.Extract(archive,outputDir,out int exitCode);
                bool success = exitCode < 2;

                Console.WriteLine($"[7-zip] Processed '{Path.GetFileName(archive)}' with exit status {exitCode switch {
                    0 => "ALL_SUCCESS",
                    1 => "7ZIP_WARNING",
                    2 => "7ZIP_FATAL_ERROR",
                    7 => "7ZIP_CMD_ERROR",
                    8 => "7ZIP_NOT_ENOUGH_MEMORY",
                    255 => "7ZIP_USER_STOPPED",
                    
                    10001 => "INTERNAL_UNKNOWN_STATUS",
                    _ => "UNKNOWN_STATUS"
                }} ({exitCode})");

                if (success)
                {
                    try
                    {
                        ArchiveCleaner.DeleteArchiveSet(archive);
                        Directory.Move($"{archive}.dec_temp_{session}",archive);
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"[Program] Rename failed: {ex.Message}");
                        failed.Add(archive);
                    }
                }
                else
                {
                    failed.Add(archive);
                }
            }
            //循环处理直至没有新压缩包。
            archives = ArchiveScanner.ScanArchives(scanDirs)
                .Where(x => !failed.Contains(x))
                .ToArray();
        }
        if(SevenZipExtractor.IsTableChanged) File.WriteAllLines(passwordTable, SevenZipExtractor.PasswordTable);//更新密码表
        //写入错误信息。
        if (failed.Count == 0) return 0;
        File.WriteAllLines(Path.Combine(Environment.CurrentDirectory,"BatchUnZip.Failed.txt"), failed);
        return 3;
    }
}