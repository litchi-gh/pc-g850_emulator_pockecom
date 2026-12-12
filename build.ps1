$ErrorActionPreference = 'Stop'

# Builds the native core (g850core.dll) and publishes the Windows program and the command line into app\.
# ネイティブのコア（g850core.dll）を作り、Windows 版とコマンドラインを app\ に出す。
Push-Location $PSScriptRoot
try {
    & cmd /d /c tools\build-native.cmd
    if ($LASTEXITCODE -ne 0) { throw 'Native build failed.' }
    # The program is the Avalonia one, as on Linux (src/avalonia; the WinForms src/desktop is no longer shipped).
    # Windows 版も Linux と同じ Avalonia 版（src/avalonia）。WinForms 版（src/desktop）は配らない。
    dotnet publish src/avalonia/PcG850.Avalonia.csproj -c Release -r win-x64 --self-contained true -o app -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=false -p:DebugType=none
    if ($LASTEXITCODE -ne 0) { throw 'Program build failed.' }
    # The command line and MCP server (pokecom-g850.exe) beside it, on the same core.
    # コマンドライン・MCP サーバー（pokecom-g850.exe）も同じ所に出す（コアは共通）。
    dotnet publish src/cli/PokeCom.Cli.csproj -c Release -r win-x64 --self-contained true -o app -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=false -p:DebugType=none
    if ($LASTEXITCODE -ne 0) { throw 'Command line build failed.' }
    Write-Host 'Ready: app\PC-G850.exe, app\pokecom-g850.exe'
} finally { Pop-Location }
