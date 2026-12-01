using System.Globalization;
using System.Runtime.Versioning;
using Microsoft.Win32;

namespace Windows11.ProgramList.Console;

internal sealed record InstalledApplication(
	string Name,
	string? DisplayVersion,
	string? DisplayPublisher,
	string? DisplayInstallDate);

[SupportedOSPlatform("windows")]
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
		var releaseType = key.GetValue("ReleaseType") as string;

		return Convert.ToInt32(key.GetValue("SystemComponent", 0)) == 1
			|| string.Equals(releaseType, "Update", StringComparison.OrdinalIgnoreCase)
			|| string.Equals(releaseType, "Security Update", StringComparison.OrdinalIgnoreCase);
	}

	private static string BuildIdentity(InstalledApplication application)
	{
		return string.Join("|", application.Name, application.DisplayVersion, application.DisplayPublisher);
	}

	private static string? FormatInstallDate(string? value)
	{
		return DateTime.TryParseExact(
			value,
			"yyyyMMdd",
			CultureInfo.InvariantCulture,
			DateTimeStyles.None,
			out var date)
			? date.ToString("yyyy-MM-dd")
			: value;
	}
}
