using Windows11.ProgramList.Console;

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
		TrimForDisplay(application.DisplayVersion, 18),
		TrimForDisplay(application.DisplayPublisher, 22),
		application.DisplayInstallDate);
}

return 0;

static string TrimForDisplay(string? value, int maximumLength)
{
	var text = string.IsNullOrWhiteSpace(value) ? "-" : value.Trim();
	return text.Length <= maximumLength ? text : $"{text[..(maximumLength - 3)]}...";
}
