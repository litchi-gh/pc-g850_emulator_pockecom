@echo off
setlocal
set "PATH=%ProgramFiles(x86)%\Microsoft Visual Studio\Installer;%PATH%"
for /f "usebackq tokens=*" %%i in (`"%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe" -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath`) do set "VSINSTALL=%%i"
if not defined VSINSTALL exit /b 1
call "%VSINSTALL%\VC\Auxiliary\Build\vcvars64.bat" >nul
if not exist "%~dp0..\bin\obj" mkdir "%~dp0..\bin\obj"
pushd "%~dp0..\tests"
cl /nologo /utf-8 /std:c++17 /O2 /EHsc test_core.cpp ..\src\native\g850.cpp ..\bin\obj\z80.obj /Fo:..\bin\obj\ /Fe:..\bin\test_core.exe >nul
set "RESULT=%errorlevel%"
popd
if not "%RESULT%"=="0" exit /b %RESULT%
"%~dp0..\bin\test_core.exe" %*
