using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace BatchUnZip;

internal static class SevenZipExtractor
{
    public static HashSet<string> PasswordTable = [];
    public static bool IsTableChanged = false;

    public static void Extract(string archivePath, string outputDir, out int exitCode)
    {
        exitCode = 10001;
        // 无需密码 → 直接解压
        if (!IsRequiresPassword(archivePath))
        {
            ExecuteExtract(archivePath, outputDir, null, out exitCode);
            return;
        }

        Console.WriteLine($"[7-zip] Password required for '{archivePath}':");

        // ① 遍历密码表尝试
        Console.WriteLine($"[7-zip] Testing PasswordTable...");
        foreach (string pwd in PasswordTable)
        {
            ExecuteExtract(archivePath, outputDir, pwd, out exitCode);
            if (exitCode <= 1)
                return;
        }

        // ② 调用 UNISFindPswd.exe 查数据库
        Console.WriteLine($"[7-zip] Testing UNISFindPswd...");
        if (TryFindPasswordFromDatabase(archivePath, out string? dbPassword))
        {
            ExecuteExtract(archivePath, outputDir, dbPassword, out exitCode);
            if (exitCode <= 1)
            {
                PasswordTable.Add(dbPassword!);
                IsTableChanged = true;
                return;
            }
        }

        // ③ 最终 fallback：用户输入
        Console.Write("[7-zip] No password found in test.Input password manually: ");
        string userPassword = Console.ReadLine() ?? string.Empty;
        ExecuteExtract(archivePath, outputDir, userPassword, out exitCode);
        if (exitCode <= 1)
        {
            if (!string.IsNullOrEmpty(userPassword))
            {
                PasswordTable.Add(userPassword);
                IsTableChanged = true;
            }
        }
    }

    private static bool IsRequiresPassword(string archivePath)
    {
        var psi = new ProcessStartInfo
        {
            FileName = "7z.exe",
            ArgumentList =
            {
                "l",
                "-slt",
                "-p",
                "-sccUTF-8",
                archivePath
            },
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };
        using var process = Process.Start(psi)!;
        string output = process.StandardOutput.ReadToEnd();
        string error = process.StandardError.ReadToEnd();
        process.WaitForExit();
        string text = output + Environment.NewLine + error;
        if (string.IsNullOrWhiteSpace(text))
            return false;
        return
            text.Contains(
                "Encrypted = +",
                StringComparison.OrdinalIgnoreCase)
            ||
            text.Contains(
                "Cannot open encrypted archive. Wrong password?",
                StringComparison.OrdinalIgnoreCase)
            ||
            text.Contains(
                "Can not open encrypted archive. Wrong password?",
                StringComparison.OrdinalIgnoreCase);
    }

    private static void ExecuteExtract(
        string archivePath,
        string outputDir,
        string? password,
        out int exitCode)
    {
        var psi = new ProcessStartInfo
        {
            FileName = "7z.exe",
            UseShellExecute = false,
            CreateNoWindow = true,
            ArgumentList =
            {
                "x",
                "-y",
                "-sccUTF-8",
                archivePath,
                $"-o{outputDir}"
            },
        };
        if (!string.IsNullOrEmpty(password))
            psi.ArgumentList.Add($"-p{password}");

        using var process = Process.Start(psi)!;
        process.WaitForExit();
        exitCode = process.ExitCode;
    }

    /// <summary>
    /// 调用 UNISFindPswd.exe 查询数据库中的密码。
    /// 成功时 stdout 第一行为密码，失败时打印错误信息。
    /// </summary>
    private static bool TryFindPasswordFromDatabase(
        string archivePath,
        out string? password)
    {
        password = null;
        var psi = new ProcessStartInfo
        {
            FileName = "UNISFindPswd.exe",
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        psi.ArgumentList.Add(archivePath);

        using var process = Process.Start(psi)!;
        string output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        if (process.ExitCode != 0)
        {
            Console.WriteLine($"[UNIS] Password could not be found because {process.ExitCode switch {
                1 => "NO_INPUT_FILE",
                -1 => "UNIS_CORE_ERROR",
                2 => "ARCHIVE_REQUIREMENTS_NOT_MET",
                _ => "UNIS_GENERAL_ERROR"
            }}");
            return false;
        }
        // 取第一行，去除首尾空白（含换行符）
        using var reader = new StringReader(output);
        password = reader.ReadLine()?.Trim();

        if (string.IsNullOrEmpty(password))
        {
            Console.WriteLine($"[UNIS] Empty password.");
            return false;
        }
        return true;
    }
}