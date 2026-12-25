# アプリを発行し、インストーラーを dist に作る。.NET SDK と Inno Setup 6 が必要
$ErrorActionPreference = 'Stop'
$project = Join-Path $PSScriptRoot 'DeepSeekTaskbarPet.csproj'
$stage = Join-Path ([IO.Path]::GetTempPath()) 'ds-taskbar-pet-build\stage'
$version = ([xml][IO.File]::ReadAllText($project)).SelectSingleNode('//Version').InnerText

$iscc = @(
    (Get-Command ISCC.exe -ErrorAction SilentlyContinue).Source
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe"
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe"
) | Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1
if (-not $iscc) { throw 'Inno Setup 6 が見つかりません' }

if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
# 使う人が .NET を入れなくても動くように、必要なものをすべて含める
dotnet publish $project -c Release -r win-x64 --self-contained -p:DebugType=none -o $stage --nologo -v q
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

& $iscc /Qp "/DAppVersion=$version" "/DStage=$stage" (Join-Path $PSScriptRoot 'installer\setup.iss')
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
Get-Item (Join-Path $PSScriptRoot "dist\DeepSeekTaskbarPet-Setup-$version.exe") | ForEach-Object { '{0}  {1:N1} MB' -f $_.FullName, ($_.Length / 1MB) }
