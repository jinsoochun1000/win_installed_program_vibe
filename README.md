# win_installed_program_vibe

Windows 11에서 **사용자가 설치한 프로그램 목록**을 레지스트리에서 읽어 콘솔 표로 출력하는 .NET 콘솔 앱 모음입니다.

같은 요구사항([prompt.md](prompt.md): `windows11_installed_program`)을 서로 다른 AI 코딩 도구로 구현한 **세 가지 버전**이 들어 있으며, 각 구현의 접근 방식과 결과를 비교하는 것이 이 저장소의 목적입니다.

---

## 1. 폴더 구조

```
win_installed_program_vibe/
├─ .gitignore                         # .NET / VS / VS Code / Rider 용 무시 규칙
├─ prompt.md                          # 원본 요구사항 (한 줄)
├─ README.md                          # 이 문서
│
├─ Windows11.PG.List/                 # [A] 단일 파일, 가장 엄격한 필터
│  ├─ Console.Windows11.PG.List.csproj   (AssemblyName: PgList)
│  └─ Program.cs
│
├─ Windows11.PG.List.Codex/           # [B] Codex 버전, 단일 파일
│  ├─ Windows11.PG.List.csproj           (AssemblyName: Windows11.PG.List)
│  └─ Program.cs
│
└─ Windows11_Program_List_Cursor/     # [C] Cursor 버전, 파일 분리 + 솔루션
   ├─ Windows11.ProgramList.Console.slnx
   ├─ Windows11.ProgramList.Console.csproj
   ├─ CursorProgram.cs                   (진입점 / 출력)
   └─ InstalledApplicationReader.cs      (레지스트리 조회 로직)
```

> 루트에는 솔루션 파일이 없습니다. 각 프로젝트는 독립적으로 빌드·실행합니다.

## 2. 개발 환경

| 항목 | 내용 |
|---|---|
| OS | Windows 10/11 (레지스트리 API 사용, Windows 전용) |
| SDK | .NET 10 SDK 이상 (`net10.0-windows` 타깃). .NET 11 SDK에서도 빌드 확인 |
| 언어 기능 | Top-level statements, `record`, `ImplicitUsings`, `Nullable` 활성화 |
| 외부 패키지 | 없음 (`Microsoft.Win32.Registry`는 Windows 타깃 BCL에 포함) |
| IDE | Visual Studio 2022+(17.13 이상은 `.slnx` 지원), VS Code + C# Dev Kit, Rider |

## 3. 빌드 및 실행

저장소 루트에서:

```powershell
# [A] Windows11.PG.List  → PgList.exe
dotnet run --project Windows11.PG.List/Console.Windows11.PG.List.csproj

# [B] Codex 버전         → Windows11.PG.List.exe
dotnet run --project Windows11.PG.List.Codex/Windows11.PG.List.csproj

# [C] Cursor 버전        → Windows11.ProgramList.Console.exe
dotnet run --project Windows11_Program_List_Cursor/Windows11.ProgramList.Console.csproj
# 또는 솔루션 단위 빌드
dotnet build Windows11_Program_List_Cursor/Windows11.ProgramList.Console.slnx
```

- 관리자 권한은 필요 없습니다 (Uninstall 키는 일반 사용자도 읽기 가능).
- 결과를 파일로 저장: `dotnet run --project <csproj> > programs.txt`
- 단일 실행 파일 배포 예:
  `dotnet publish <csproj> -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true`
- 솔루션(`.slnx`) 빌드에 `-o` 옵션을 주면 `NETSDK1194` 경고가 납니다. 출력 경로를 지정하려면 `.csproj`를 직접 빌드하세요.

**종료 코드**: `0` 정상, `1` Windows가 아닌 OS에서 실행.

### 출력 예 ([B]/[C], 데이터 행은 예시)

```
Windows 11 사용자 설치 프로그램 목록
--------------------------------------------------------------------------------------------
총 107개 프로그램

프로그램                                       버전                 게시자                    설치일
--------------------------------------------------------------------------------------------
7-Zip 24.08 (x64)                          24.08              Igor Pavlov            2026-03-14
...
```

## 4. 동작 원리 (공통)

세 버전 모두 Windows의 "앱 및 기능"이 사용하는 **Uninstall 레지스트리 키**를 읽습니다.

| 하이브 / 뷰 | 경로 | 대상 |
|---|---|---|
| `HKLM` 64비트 | `SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall` | 모든 사용자용 64비트 앱 |
| `HKLM` 32비트 | `SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall` | 모든 사용자용 32비트 앱 |
| `HKCU` | `SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall` | 현재 사용자 전용 앱 |

각 하위 키에서 읽는 값:

| 레지스트리 값 | 용도 |
|---|---|
| `DisplayName` | 프로그램 이름 (없으면 항목 제외) |
| `DisplayVersion` | 버전 |
| `Publisher` | 게시자 |
| `InstallDate` | 설치일 (`yyyyMMdd` 문자열 → `yyyy-MM-dd`로 변환) |
| `SystemComponent` | `1`이면 시스템 구성 요소로 보고 제외 |
| `ReleaseType` | `Update` 등이면 업데이트로 보고 제외 |
| `ParentKeyName` | ([A]만) 값이 있으면 다른 제품의 패치로 보고 제외 |

처리 흐름: **수집 → 필터링 → 중복 제거 → 이름순 정렬 → 고정폭 표 출력**(UTF-8 콘솔 인코딩 설정 후 긴 문자열은 잘라서 출력).

## 5. 구현별 비교

| 구분 | [A] Windows11.PG.List | [B] Codex | [C] Cursor |
|---|---|---|---|
| 파일 구성 | `Program.cs` 1개 | `Program.cs` 1개 | 진입점 + Reader 분리, 네임스페이스 `Windows11.ProgramList.Console` |
| 레지스트리 접근 | `Registry.LocalMachine/CurrentUser` + `WOW6432Node` 경로 직접 지정 | `RegistryKey.OpenBaseKey(hive, RegistryView.Registry64/32)` | [B]와 동일 |
| 제외 조건 | `SystemComponent=1`, `ParentKeyName` 있음, `ReleaseType` ∈ {Update, Hotfix, Security Update, Update Rollup}, 키 이름이 `KB`로 시작 | `SystemComponent=1`, `ReleaseType` ∈ {Update, Security Update} | [B]와 동일 |
| 중복 제거 키 | `(Name, Publisher)` – 먼저 수집된 항목 유지 | `Name\|Version\|Publisher` (대소문자 무시) – 나중 항목이 덮어씀 | [B]와 동일 |
| 정렬 | `CurrentCultureIgnoreCase` | `OrdinalIgnoreCase` | `OrdinalIgnoreCase` |
| 설치일 | `DateTime?` (파싱 실패 시 `-`) | `string?` (파싱 실패 시 원본 문자열) | [B]와 동일 |
| 예외 처리 | 없음 | `UnauthorizedAccessException`, `IOException` 무시 | [B]와 동일 + `[SupportedOSPlatform("windows")]` |
| 오류 메시지 출력 | stdout | stderr | stderr |
| 말줄임 | `…` (1글자) | `...` (3글자) | `...` |

**요약**
- [A]는 필터가 가장 엄격해 업데이트/패치 항목이 적게 나옵니다. 같은 PC에서 [A] 105개, [B]·[C] 107개로 차이가 났습니다.
- [B]와 [C]는 로직이 사실상 같고, [C]는 [B]를 파일 단위로 리팩터링해 유지보수·테스트에 더 적합한 구조입니다.
- 새 기능을 추가한다면 **[C]를 기준**으로 하고, 필터 규칙은 [A]의 것을 가져오는 것을 권장합니다.

## 6. 확장 가이드

| 하고 싶은 일 | 수정 위치 ([C] 기준) |
|---|---|
| 출력 필드 추가 (예: `InstallLocation`, `EstimatedSize`) | `InstalledApplication` record에 속성 추가 → `ReadHive`에서 `GetValue` → `CursorProgram.cs` 출력 형식 |
| 필터 규칙 강화 | `IsSystemComponent()` – [A]의 `ParentKeyName`, `KB*`, `Hotfix` 조건 참고 |
| CSV/JSON 출력 | `CursorProgram.cs`에서 `System.Text.Json.JsonSerializer.Serialize(applications)` 또는 CSV writer 추가, 명령줄 인수로 형식 선택 |
| 검색/필터 옵션 | top-level `args`로 이름·게시자 필터 처리 |
| 단위 테스트 | `InstalledApplicationReader`가 `RegistryKey`에 직접 의존하므로, 값 조회를 인터페이스로 추상화한 뒤 xUnit 프로젝트 추가 |

## 7. 알려진 제한 사항

- **Microsoft Store(MSIX/AppX) 앱은 포함되지 않습니다.** 이 앱들은 Uninstall 키에 등록되지 않습니다. 필요하면 `Get-AppxPackage` 또는 `Windows.Management.Deployment.PackageManager` API를 사용해야 합니다.
- **한글 등 전각 문자는 표 정렬이 어긋납니다.** `{0,-42}` 패딩은 글자 수 기준이라 콘솔 표시 폭(전각=2칸)과 다릅니다.
- 다른 사용자 계정(`HKU\<SID>`)에만 설치된 프로그램은 조회하지 않습니다.
- `InstallDate`가 비어 있거나 형식이 다른 항목이 흔합니다 (설치 프로그램마다 다름).
- [A]는 예외 처리가 없어 레지스트리 접근이 거부되면 프로그램이 종료될 수 있습니다.

## 8. 기타

- `bin/`, `obj/`, `.vs/` 등 빌드 산출물은 [.gitignore](.gitignore)로 제외됩니다.
- 커밋 이력상 `Console.Windows11.PG.List/` → `Windows11.PG.List/`, `Program.cs` → `CursorProgram.cs` 로 이름이 변경되었습니다.
- 작업 트리에서 `windows11_installed_program.md`가 `prompt.md`로 바뀐 상태이며 아직 커밋되지 않았습니다.
