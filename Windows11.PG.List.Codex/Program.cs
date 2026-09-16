using Microsoft.Win32;

if (!OperatingSystem.IsWindows())
{
	Console.Error.WriteLine("이 프로그램은 Windows에서만 실행할 수 있습니다.");
	return 1;
}

Console.OutputEncoding = System.Text.Encoding.UTF8;
Console.WriteLine("Windows 11 사용자 설치 프로그램 목록");
Console.WriteLine(new string('-', 92));

var applications = InstalledApplicationReader.ReadAll();

if (applications.Count == 0)
{
	Console.WriteLine("설치된 프로그램 정보를 찾지 못했습니다.");
	return 0;
}

Console.WriteLine($"총 {applications.Count}개 프로그램\n");
Console.WriteLine("{0,-42} {1,-18} {2,-22} {3}", "프로그램", "버전", "게시자", "설치일");
Console.WriteLine(new string('-', 92));

foreach (var application in applications)
{
	Console.WriteLine("{0,-42} {1,-18} {2,-22} {3}",
		TrimForDisplay(application.Name, 42),
		TrimForDisplay(application.Version, 18),
		TrimForDisplay(application.Publisher, 22),
		application.InstallDate ?? "-");
}

return 0;

static string TrimForDisplay(string? value, int maximumLength)
{
	var text = string.IsNullOrWhiteSpace(value) ? "-" : value.Trim();
	return text.Length <= maximumLength ? text : $"{text[..(maximumLength - 3)]}...";
}

internal sealed record InstalledApplication(
	string Name,
	string? Version,
	string? Publisher,
	string? InstallDate);

internal static class InstalledApplicationReader
{
	private const string UninstallPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";

	public static IReadOnlyList<InstalledApplication> ReadAll()
	{
		var applications = new Dictionary<string, InstalledApplication>(StringComparer.OrdinalIgnoreCase);

		ReadHive(RegistryHive.CurrentUser, RegistryView.Default, applications);
		ReadHive(RegistryHive.LocalMachine, RegistryView.Registry64, applications);
		ReadHive(RegistryHive.LocalMachine, RegistryView.Registry32, applications);

		return applications.Values
			.OrderBy(application => application.Name, StringComparer.OrdinalIgnoreCase)
			.ToArray();
	}

	private static void ReadHive(
		RegistryHive hive,
		RegistryView view,
		IDictionary<string, InstalledApplication> applications)
	{
		try
		{
			using var baseKey = RegistryKey.OpenBaseKey(hive, view);
			using var uninstallKey = baseKey.OpenSubKey(UninstallPath);

			if (uninstallKey is null)
			{
				return;
			}

			foreach (var subKeyName in uninstallKey.GetSubKeyNames())
			{
				using var applicationKey = uninstallKey.OpenSubKey(subKeyName);
				if (applicationKey is null || IsSystemComponent(applicationKey))
				{
					continue;
				}

				var name = applicationKey.GetValue("DisplayName") as string;
				if (string.IsNullOrWhiteSpace(name))
				{
					continue;
				}

				var application = new InstalledApplication(
					name.Trim(),
					applicationKey.GetValue("DisplayVersion") as string,
					applicationKey.GetValue("Publisher") as string,
					FormatInstallDate(applicationKey.GetValue("InstallDate") as string));

				applications[BuildIdentity(application)] = application;
			}
		}
		catch (UnauthorizedAccessException)
		{
		}
		catch (IOException)
		{
		}
	}

	private static bool IsSystemComponent(RegistryKey key)
	{
		return Convert.ToInt32(key.GetValue("SystemComponent", 0)) == 1
			|| string.Equals(key.GetValue("ReleaseType") as string, "Update", StringComparison.OrdinalIgnoreCase)
			|| string.Equals(key.GetValue("ReleaseType") as string, "Security Update", StringComparison.OrdinalIgnoreCase);
	}

	private static string BuildIdentity(InstalledApplication application)
	{
		return string.Join("|", application.Name, application.Version, application.Publisher);
	}

	private static string? FormatInstallDate(string? value)
	{
		return DateTime.TryParseExact(
			value,
			"yyyyMMdd",
			System.Globalization.CultureInfo.InvariantCulture,
			System.Globalization.DateTimeStyles.None,
			out var date)
			? date.ToString("yyyy-MM-dd")
			: value;
	}
}
