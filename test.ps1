$ErrorActionPreference = 'Stop'

# Runs the program hidden and waits for it, but not for ever: a dialog it should not show (an error)
# would wait unseen, and the tests with it.
# 隠したまま動かして終わりを待つ（見えないダイアログで止まったら、時間で打ち切る）。
function Invoke-Hidden([string[]]$Arguments, [int]$Seconds) {
    $process = Start-Process -FilePath (Join-Path $PSScriptRoot 'app\PC-G850.exe') -ArgumentList $Arguments -WindowStyle Hidden -PassThru
    if (-not $process.WaitForExit($Seconds * 1000)) { $process.Kill(); throw "PC-G850.exe $($Arguments[0]) did not finish within $Seconds s (a dialog waiting unseen?)." }
    return $process.ExitCode
}

# The core test: boots the ROM in app\rom, answers the memory clear, and computes 1+2.
# コアの試験：app\rom の ROM で起動し、メモリの初期化に答えて 1+2 を計算する。
Push-Location $PSScriptRoot
try {
    $rom = Get-ChildItem app\rom -File | Where-Object { $_.Name -match 'G850' } | Select-Object -First 1
    if (-not $rom) { throw 'No PC-G850 ROM in app\rom.' }
    & cmd /d /c tools\test-native.cmd $rom.FullName
    if ($LASTEXITCODE -ne 0) { throw 'Core test failed.' }
    # The command line: one line of BASIC on a fresh machine.
    # コマンドラインの試験：まっさらな本体で BASIC の 1 行を実行する。
    if (Test-Path app\pokecom-g850.exe) {
        $out = & app\pokecom-g850.exe --rom $rom.FullName exec 'PRINT 1+2'
        if ($LASTEXITCODE -ne 0 -or -not ($out -match '^\s+3\.$')) { throw "Command line test failed: $out" }
        Write-Host 'Command line: OK'
    }
    # The window's own test (--smoke-test): loading, the machine-code area, the debugger, the 11-pin SIO.
    # Its output holds what the ROM drew, so it goes to the temporary folder, not into the repository.
    # ウィンドウの試験（--smoke-test）：読み込み、機械語の領域、デバッグ、11 ピンの SIO。ROM が描いたものを含むので、一時フォルダに書く。
    $v = Get-ChildItem app\rom -File | Where-Object { $_.Name -ieq 'PC-G850V.ROM' } | Select-Object -First 1
    if (-not $v) { $v = $rom }
    if (Test-Path app\PC-G850.exe) {
        $smoke = Join-Path ([IO.Path]::GetTempPath()) 'pcg850-smoke'
        New-Item -ItemType Directory -Force $smoke | Out-Null
        $code = Invoke-Hidden @('--smoke-test', ('"' + $v.FullName + '"'), ('"' + $smoke + '"')) 600
        Get-Content -Encoding utf8 -LiteralPath (Join-Path $smoke 'smoke-result.txt')
        if ($code -ne 0) { throw 'Desktop smoke test failed.' }
    }
    # The guess of where machine code is CALLed, on the programs in tests/entry_bench (needs g850asm,
    # from pc-g850_tools beside the emulator or G850ASM; skipped without it).
    # CALL する番地の推定のベンチ（g850asm が要る。なければ飛ばす）。
    & dotnet run --project tests/entry_bench -c Release
    if ($LASTEXITCODE -eq 2) { Write-Warning 'Entry bench skipped: g850asm was not found.' }
    elseif ($LASTEXITCODE -ne 0) { throw 'Entry bench: a case right in the baseline is now wrong.' }
} finally { Pop-Location }
