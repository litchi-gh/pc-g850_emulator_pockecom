# Copied from PockeCom_PC-E500/Emulator/package.ps1 (2026-12-02), for the PC-G850.
# Builds the release for Windows: dist\PC-G850-Emulator-<version>-win-x64.zip (the program, the command line,
# the manual and an empty rom folder; never a ROM or the user's data), the installer
# dist\PC-G850-Emulator-<version>-win-x64-setup.exe from the same files (installer\PockeComG850.iss, added
# 2026-12-04 after the E500's), the command line's own dist\pokecom-g850-<version>-win-x64.zip, then their
# SHA-256 in dist\PC-G850-Emulator-<version>-win-x64-SHA256.txt for the release notes and the emulator's update.
# The version is PcG850.Avalonia.csproj's <Version>. Needs Inno Setup 6 (ISCC.exe), found where winget or its
# installer puts it, or given with -Iscc. The emulator's update looks for the names ending in -win-x64-setup.exe
# and -SHA256.txt (src/ui/UpdateCheck.cs): keep them.
# Windows 用の配布物を dist\ に作る：プログラムの zip（エミュレータ・コマンドライン・使い方・空の rom フォルダ。ROM と利用者のデータは入れない）、
# 同じファイルから作るインストーラー（installer\PockeComG850.iss。Inno Setup 6 が要る）、コマンドラインだけの zip、
# リリースの本文とエミュレータの更新が使う SHA-256 の一覧。更新は名前の終わり（-win-x64-setup.exe、-SHA256.txt）で探すので変えない。
#   powershell -ExecutionPolicy Bypass -File package.ps1 [-SkipBuild] [-Iscc <path>]
param([switch]$SkipBuild, [string]$Iscc = '')
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    if (-not $SkipBuild) {
        & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'build.ps1')
        if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
    }
    $version = ([xml](Get-Content -LiteralPath 'src/avalonia/PcG850.Avalonia.csproj' -Raw)).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
    if (-not $version) { throw 'No <Version> in PcG850.Avalonia.csproj.' }
    # The Avalonia program and the native libraries it draws with, beside the command line and the core.
    # Avalonia 版のプログラムと、描画に使うネイティブのライブラリ、コマンドライン、コア。
    $programs = 'PC-G850.exe', 'pokecom-g850.exe', 'g850core.dll', 'libSkiaSharp.dll', 'libHarfBuzzSharp.dll', 'av_libglesv2.dll'
    foreach ($f in $programs | ForEach-Object { "app/$_" }) {
        if (-not (Test-Path -LiteralPath $f)) { throw "No $f (run build.ps1)." }
    }

    # The release's files, gathered once: the programs, their licences and the manual,
    # with an empty rom folder. Never the user's data (app\rom, app\state).
    # 配布するファイルを1つのフォルダに集める（プログラム・ライセンス・使い方と、空の rom フォルダ。app\rom・app\state は入れない）。
    $dist = Join-Path $PSScriptRoot 'dist'
    $stage = Join-Path $dist 'stage'
    if (Test-Path $stage) { Remove-Item -LiteralPath $stage -Recurse -Force }
    New-Item -ItemType Directory -Force $stage | Out-Null
    foreach ($f in $programs) {
        Copy-Item -LiteralPath (Join-Path 'app' $f) -Destination $stage
    }
    Copy-Item -LiteralPath 'LICENSE', 'THIRD_PARTY_NOTICES.md' -Destination $stage
    Copy-Item -Path 'third_party/dotnet/DOTNET-*.txt', 'third_party/avalonia/*.txt' -Destination $stage
    $utf8 = New-Object System.Text.UTF8Encoding($false)
    $text = [System.IO.File]::ReadAllText((Join-Path $PSScriptRoot 'packaging/windows/README.txt'), $utf8).Replace('@VERSION@', $version).Replace("`r`n", "`n").Replace("`n", "`r`n")
    [System.IO.File]::WriteAllText((Join-Path $stage 'README.txt'), $text, (New-Object System.Text.UTF8Encoding($true)))
    if (Test-Path -LiteralPath 'app/manual/index.html') {
        New-Item -ItemType Directory -Force (Join-Path $stage 'manual') | Out-Null
        Copy-Item -Path 'app/manual/*.html' -Destination (Join-Path $stage 'manual')
        foreach ($dir in 'app/manual/images', 'app/manual/images-en') {
            if (Test-Path -LiteralPath $dir) { Copy-Item -LiteralPath $dir -Destination (Join-Path $stage 'manual') -Recurse }
        }
    } else { Write-Warning 'No app\manual\index.html: the zip has no manual folder.' }
    New-Item -ItemType Directory -Force (Join-Path $stage 'rom') | Out-Null
    # Nothing of this PC: no ROM image, no state, no settings.
    # この PC のものは入れない（ROM・状態・設定なし）。
    $mine = Get-ChildItem -LiteralPath $stage -Recurse -File | Where-Object { $_.Extension -in '.rom', '.g850state', '.ram' -or $_.Name -eq 'settings.json' }
    if ($mine) { throw "Not for a release: $($mine.FullName -join ', ')" }

    # The zip, its folders kept even when empty.
    $name = "PC-G850-Emulator-$version-win-x64"
    $zip = Join-Path $dist "$name.zip"
    if (Test-Path $zip) { Remove-Item -LiteralPath $zip -Force }
    Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
    $archive = [System.IO.Compression.ZipFile]::Open($zip, 'Create')
    try {
        foreach ($item in Get-ChildItem -LiteralPath $stage -Recurse) {
            $entry = $item.FullName.Substring($stage.Length + 1).Replace('\', '/')
            if ($item.PSIsContainer) {
                if (-not (Get-ChildItem -LiteralPath $item.FullName -Force)) { $archive.CreateEntry("$entry/") | Out-Null }
            } else {
                [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $item.FullName, $entry, 'Optimal') | Out-Null
            }
        }
    } finally { $archive.Dispose() }

    # The installer, from the same folder.
    # インストーラーも同じフォルダから作る。
    if (-not $Iscc) {
        $Iscc = @("$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe", "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe", "$env:ProgramFiles\Inno Setup 6\ISCC.exe") |
            Where-Object { Test-Path $_ } | Select-Object -First 1
    }
    if (-not $Iscc) { throw 'Inno Setup 6 (ISCC.exe) not found: winget install JRSoftware.InnoSetup, or pass -Iscc.' }
    & $Iscc /Q "/DAppVersion=$version" "/DAppSource=$stage" (Join-Path $PSScriptRoot 'installer/PockeComG850.iss')
    if ($LASTEXITCODE -ne 0) { throw 'Installer build failed.' }
    $setup = "$name-setup.exe"
    if (-not (Test-Path -LiteralPath (Join-Path $dist $setup))) { throw "No dist\$setup after the installer build." }
    Remove-Item -LiteralPath $stage -Recurse -Force

    # The command line, in a zip of its own.
    & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'tools/package-pokecom-g850.ps1')
    if ($LASTEXITCODE -ne 0) { throw 'The command line was not packaged.' }
    $cliZip = "pokecom-g850-$version-win-x64.zip"
    if (-not (Test-Path -LiteralPath (Join-Path $dist $cliZip))) { throw "No dist\$cliZip (is src/cli another version?)." }

    # No file is signed, so the release notes carry their SHA-256 for users to check a
    # download against, in the form sha256sum -c reads.
    # 署名がないので、リリースの本文に載せる SHA-256 を書き出す（sha256sum -c で読める形）。
    $packages = Get-ChildItem -LiteralPath $dist -File | Where-Object { $_.Name -eq "$name.zip" -or $_.Name -eq $setup -or $_.Name -eq $cliZip } | Sort-Object Name
    $sums = Join-Path $dist "$name-SHA256.txt"
    $lines = $packages | ForEach-Object { '{0} *{1}' -f (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant(), $_.Name }
    [System.IO.File]::WriteAllText($sums, (($lines -join "`n") + "`n"), $utf8)
    $packages | ForEach-Object { Write-Host ("Ready: dist\{0} ({1:N1} MB)" -f $_.Name, ($_.Length / 1MB)) }
    Write-Host "Ready: dist\$name-SHA256.txt"
    Write-Host ''
    Write-Host 'For the release notes:'
    Write-Host '## SHA-256'
    Write-Host '```'
    $lines | ForEach-Object { Write-Host $_ }
    Write-Host '```'
} finally { Pop-Location }
