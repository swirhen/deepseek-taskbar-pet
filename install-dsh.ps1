# DeepSeek Harness の ~/.dsh/cordis.patch.yml に、ペットへ通知するプラグインを登録する。何度実行しても増えない
# 在 DeepSeek Harness 的 ~/.dsh/cordis.patch.yml 中登记通知桌宠的插件。重复运行也不会重复添加
#   .\install-dsh.ps1            登録する（ほかの設定は残す） / 登记（保留其他设置）
#   .\install-dsh.ps1 -Remove    このペットの登録だけを外す / 只移除本桌宠的登记
#   -DshHome で、設定フォルダの場所を変えられる / 可用 -DshHome 指定其他设置文件夹
param([switch]$Remove, [string]$DshHome = $(if ($env:DSH_HOME) { $env:DSH_HOME } else { Join-Path $HOME '.dsh' }))
$ErrorActionPreference = 'Stop'

$path = Join-Path $DshHome 'cordis.patch.yml'
$plugin = Join-Path $PSScriptRoot 'dsh\taskbar-pet.mjs'
$settings = Join-Path $PSScriptRoot 'settings.json'
$text = if (Test-Path $settings) { [IO.File]::ReadAllText($settings) } else { '' }
$port = if ($text -match '(?m)^\s*"port"\s*:\s*(\d+)') { [int]$Matches[1] } else { 47831 }
$say = if ($text -match '(?m)^\s*"language"\s*:\s*"cn"') {
    @{ NoHome = '找不到 DeepSeek Harness 的设置文件夹: '; Format = '文件格式与预期不同，未写入: '; Same = '无需更改'; Backup = '已备份原文件: '; Removed = '已移除登记: '; Added = '已登记: '; Restart = '如果 DeepSeek Harness 正在运行，请重新启动' }
} else {
    @{ NoHome = 'DeepSeek Harness の設定フォルダが見つかりません: '; Format = '書式が想定と違うため、書き込みませんでした: '; Same = '設定の変更はありません'; Backup = '元のファイルを残しました: '; Removed = '登録を外しました: '; Added = '登録しました: '; Restart = 'DeepSeek Harness が動いていれば、再起動してください' }
}
if (-not (Test-Path $DshHome)) { throw ($say.NoHome + $DshHome) }

$begin = '# >>> deepseek-taskbar-pet（install-dsh.ps1 が書いた部分）'
$end = '# <<< deepseek-taskbar-pet'
$before = if (Test-Path $path) { [IO.File]::ReadAllText($path) } else { '' }
$rest = [regex]::Replace($before, "(?ms)^$([regex]::Escape($begin)).*?^$([regex]::Escape($end))[^\n]*(\n|\z)", '')

if ($Remove) {
    $after = $rest
} else {
    # 末尾に項目を足すので、左端から始まる箇条書きでなければ手を付けない
    $first = $rest -split '\r?\n' | Where-Object { $_.Trim() -and $_ -notmatch '^\s*#' } | Select-Object -First 1
    if ($first -and $first -notmatch '^-(\s|$)') { throw ($say.Format + $path) }

    $name = $plugin.Replace("'", "''")
    $block = @($begin, '- insert:', '    - id: deepseek-taskbar-pet', "      name: '$name'", '      config:', "        port: $port", $end) -join "`n"
    if ($rest -and -not $rest.EndsWith("`n")) { $rest += "`n" }
    $after = $rest + $block + "`n"
}

if ($after -eq $before) { Write-Host $say.Same; return }
if (Test-Path $path) {
    $backup = "$path.bak-$(Get-Date -Format 'yyyyMMdd-HHmmss')"
    Copy-Item $path $backup
    Write-Host ($say.Backup + $backup)
}
if ($after.Trim()) { [IO.File]::WriteAllText($path, $after, (New-Object Text.UTF8Encoding $false)) }
else { Remove-Item $path }
if ($Remove) { Write-Host ($say.Removed + $path) }
else { Write-Host ($say.Added + $path); Write-Host $say.Restart }
