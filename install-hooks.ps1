# Codex の ~/.codex/hooks.json に、ペットへ通知するフックを登録する。何度実行しても増えない
# 在 Codex 的 ~/.codex/hooks.json 中登记通知桌宠的钩子。重复运行也不会重复添加
#   .\install-hooks.ps1           登録する（ほかのフックは残す） / 登记（保留其他钩子）
#   .\install-hooks.ps1 -Remove   このペットのフックだけを外す / 只移除本桌宠的钩子
param([switch]$Remove)
$ErrorActionPreference = 'Stop'

$codexHome = if ($env:CODEX_HOME) { $env:CODEX_HOME } else { Join-Path $HOME '.codex' }
$path = Join-Path $codexHome 'hooks.json'
$settings = Join-Path $PSScriptRoot 'settings.json'
$text = if (Test-Path $settings) { [IO.File]::ReadAllText($settings) } else { '' }
$port = if ($text -match '(?m)^\s*"port"\s*:\s*(\d+)') { [int]$Matches[1] } else { 47831 }
$say = if ($text -match '(?m)^\s*"language"\s*:\s*"cn"') {
    @{ NoHome = '找不到 Codex 的设置文件夹: '; Same = '无需更改'; Backup = '已备份原文件: '; Removed = '已移除钩子: '; Added = '已登记钩子: '; Approve = '如果 Codex 要求确认钩子，请查看内容后批准' }
} else {
    @{ NoHome = 'Codex の設定フォルダが見つかりません: '; Same = '変更はありません'; Backup = '元のファイルを残しました: '; Removed = 'フックを外しました: '; Added = 'フックを登録しました: '; Approve = 'Codex でフックの確認を求められたら、内容を見て承認してください' }
}
if (-not (Test-Path $codexHome)) { throw ($say.NoHome + $codexHome) }

# Codex は環境によって cmd か PowerShell でコマンドを実行する。@- と || は PowerShell では構文エラーになるので、
# どちらから呼ばれても cmd の中で動くように包む。|| 以降は、ペットが動いていなくても失敗扱いにしないため
$command = "cmd.exe /d /s /c `"curl.exe -s -m 1 -o NUL --data-binary @- http://127.0.0.1:$port/hook || exit /b 0`""
$mine = 'curl\.exe .* http://127\.0\.0\.1:\d+/hook \|\| exit /b 0"?$'
$events = 'UserPromptSubmit', 'PermissionRequest', 'PostToolUse', 'Stop', 'Interrupt'

$root = if (Test-Path $path) { [IO.File]::ReadAllText($path) | ConvertFrom-Json } else { [pscustomobject]@{} }
if (-not $root.PSObject.Properties['hooks']) { $root | Add-Member hooks ([pscustomobject]@{}) }
$before = $root | ConvertTo-Json -Depth 32

foreach ($name in $events) {
    $groups = @(if ($root.hooks.PSObject.Properties[$name]) { $root.hooks.$name })
    # Interrupt の上限は 3 秒。ほかは PowerShell の起動が遅いときに備えて長めにする
    $limit = if ($name -eq 'Interrupt') { 3 } else { 10 }
    $handler = [ordered]@{ type = 'command'; command = $command; timeout = $limit }
    # ツールの実行ごとに呼ばれるので、Codex を待たせない
    if ($name -eq 'PostToolUse') { $handler.async = $true }
    $group = [pscustomobject]@{ hooks = @([pscustomobject]$handler) }

    # Codex はフックの承認を並び順でも覚えているので、既存の分は動かさず、ペットの分は末尾に足す
    $found = $false
    $next = @(foreach ($g in $groups) {
        if (@($g.hooks).Count -eq 1 -and $g.hooks[0].command -match $mine) {
            if (-not $Remove -and -not $found) { $found = $true; $group }
        } else { $g }
    })
    if (-not $Remove -and -not $found) { $next += $group }

    if ($next.Count) { $root.hooks | Add-Member $name $next -Force }
    else { $root.hooks.PSObject.Properties.Remove($name) }
}

$after = $root | ConvertTo-Json -Depth 32
if ($after -eq $before) { Write-Host $say.Same; return }
if (Test-Path $path) {
    $backup = "$path.bak-$(Get-Date -Format 'yyyyMMdd-HHmmss')"
    Copy-Item $path $backup
    Write-Host ($say.Backup + $backup)
}
[IO.File]::WriteAllText($path, $after + "`n", (New-Object Text.UTF8Encoding $false))
if ($Remove) { Write-Host ($say.Removed + $path) }
else { Write-Host ($say.Added + $path); Write-Host $say.Approve }
