using Microsoft.Win32;

if (!OperatingSystem.IsWindows())
{
    Console.WriteLine("이 프로그램은 Windows에서만 실행할 수 있습니다.");
    return 1;
}

var programs = InstalledProgramReader.GetUserInstalledPrograms();

Console.OutputEncoding = System.Text.Encoding.UTF8;
Console.WriteLine($"사용자가 설치한 프로그램 목록 ({programs.Count}개)");
Console.WriteLine(new string('-', 100));
Console.WriteLine($"{"이름",-45} {"버전",-15} {"게시자",-25} 설치일");
Console.WriteLine(new string('-', 100));

foreach (var p in programs)
{
    var name = Truncate(p.Name, 44);
    var version = Truncate(p.Version ?? "-", 14);
    var publisher = Truncate(p.Publisher ?? "-", 24);
    var installDate = p.InstallDate?.ToString("yyyy-MM-dd") ?? "-";
    Console.WriteLine($"{name,-45} {version,-15} {publisher,-25} {installDate}");
}

return 0;

static string Truncate(string value, int maxLength) =>
    value.Length <= maxLength ? value : value[..(maxLength - 1)] + "…";

/// <summary>
/// Windows 레지스트리의 Uninstall 키를 읽어 사용자가 직접 설치한 프로그램 목록을 조회합니다.
/// (OS/드라이버 구성 요소, Windows 업데이트 등 시스템 항목은 제외)
/// </summary>
internal static class InstalledProgramReader
{
    private const string UninstallSubKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";
    private const string UninstallSubKeyWow6432 = @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall";

    public static List<InstalledProgram> GetUserInstalledPrograms()
    {
        var results = new List<InstalledProgram>();

        CollectFrom(Registry.LocalMachine, UninstallSubKey, results);
        CollectFrom(Registry.LocalMachine, UninstallSubKeyWow6432, results);
        CollectFrom(Registry.CurrentUser, UninstallSubKey, results);

        return results
            .Where(p => !string.IsNullOrWhiteSpace(p.Name))
            .Where(p => !p.IsSystemComponent)
            .Where(p => !p.IsWindowsUpdate)
            .GroupBy(p => (p.Name, p.Publisher))
            .Select(g => g.First())
            .OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    private static void CollectFrom(RegistryKey root, string subKeyPath, List<InstalledProgram> results)
    {
        using var uninstallKey = root.OpenSubKey(subKeyPath);
        if (uninstallKey is null) return;

        foreach (var subKeyName in uninstallKey.GetSubKeyNames())
        {
            using var subKey = uninstallKey.OpenSubKey(subKeyName);
            if (subKey is null) continue;

            var displayName = subKey.GetValue("DisplayName") as string;
            if (string.IsNullOrWhiteSpace(displayName)) continue;

            var systemComponent = Convert.ToInt32(subKey.GetValue("SystemComponent", 0));
            var parentKeyName = subKey.GetValue("ParentKeyName") as string;
            var releaseType = subKey.GetValue("ReleaseType") as string;

            results.Add(new InstalledProgram(
                Name: displayName.Trim(),
                Version: subKey.GetValue("DisplayVersion") as string,
                Publisher: subKey.GetValue("Publisher") as string,
                InstallDate: ParseInstallDate(subKey.GetValue("InstallDate") as string),
                IsSystemComponent: systemComponent == 1,
                IsWindowsUpdate: !string.IsNullOrEmpty(parentKeyName)
                    || releaseType is "Update" or "Hotfix" or "Security Update" or "Update Rollup"
                    || subKeyName.StartsWith("KB", StringComparison.OrdinalIgnoreCase)
            ));
        }
    }

    private static DateTime? ParseInstallDate(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        return DateTime.TryParseExact(raw, "yyyyMMdd", null,
            System.Globalization.DateTimeStyles.None, out var date)
            ? date
            : null;
    }
}

internal sealed record InstalledProgram(
    string Name,
    string? Version,
    string? Publisher,
    DateTime? InstallDate,
    bool IsSystemComponent,
    bool IsWindowsUpdate);
